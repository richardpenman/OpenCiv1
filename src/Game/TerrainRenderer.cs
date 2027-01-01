using OpenCiv1.Graphics;

namespace OpenCiv1
{
	/// <summary>
	/// Draws the high resolution picture of a map square from large terrain textures of the custom artwork
	/// (TEX_GRASSLAND.png, TEX_OCEAN.png...), instead of copying it from the terrain sheet:
	/// the borders between terrains wander, the textures run on across squares so the map does not repeat,
	/// land meets the sea with a beach, and the sea is shallow, rippled and foamy near the land.
	/// Only the high resolution layer is drawn: the game's own (palette) screen does not change.
	/// It is used only with custom terrain artwork, never with the original game's pictures.
	/// </summary>
	public sealed class TerrainRenderer
	{
		private const int Size = 16 * GBitmap.HiResScale;     // high resolution pixels of a map square
		private const int MapWidth = 80;
		private const int MapHeight = 50;

		private sealed class Texture
		{
			public int Width;
			public int Height;
			public uint[] Pixels = [];

			public uint At(int x, int y)
			{
				x %= this.Width;
				y %= this.Height;

				if (x < 0)
					x += this.Width;

				if (y < 0)
					y += this.Height;

				return this.Pixels[(y * this.Width) + x];
			}
		}

		// by TerrainTypeEnum (0 - 9 land, 10 the sea); a river square shows the grassland texture
		private readonly Texture[] terrain = new Texture[11];
		private readonly Texture shallow;
		private readonly Texture beach;
		// the painted squares, one a map square (16 KB each, 64 MB for the whole map): a square is painted again only when
		// what it shows changes. Quick: painted roughly, at first sight, until the painter gets to it.
		private sealed record Painted((long, long, long) Key, uint[] Pixels, bool Quick);

		private readonly Painted?[] painted = new Painted?[MapWidth * MapHeight];
		private readonly object flowLock = new();

		// the painter: a thread that paints the explored squares ahead, nearest the view first
		private Thread? painter;
		private volatile bool stopping;
		private readonly AutoResetEvent wake = new(false);

		// roughly painted squares on the screen (where, and with which pixels), to be replaced by their finished pictures
		private sealed record ShownSquare(int X, int Y, GBitmap Screen, int ScreenX, int ScreenY, uint[] Pixels, int Unexplored, float[]? Light)
		{
			// the finished picture, kept until all the squares on the screen have theirs
			public uint[]? Finished { get; set; }
		}

		private readonly List<ShownSquare> shown = new();

		/// <summary>
		/// Paint a square roughly when it is not ready yet (and finish it soon after), rather than make the player wait for it:
		/// in the browser, where painting is several times slower
		/// </summary>
#if BROWSER
		public static bool QuickFirst { get; set; } = true;
#else
		public static bool QuickFirst { get; set; } = Environment.GetEnvironmentVariable("OPENCIV1_QUICK_MAP") == "1";
#endif

		/// <summary>
		/// While set, squares are painted in full at once in the browser too (for a few squares only)
		/// </summary>
		public bool InFull { get; set; }

		// how the rivers flow, worked out once for the whole map: for each square, the direction (0 - 3) of the square
		// the river runs on to, or -1; and how many river squares drain through it (the river widens downstream)
		private int[]? flow;
		private int[]? drained;
		// the way to the sea from a river square into which nothing runs, but which lies at the sea (a river between two
		// seas has a mouth at both ends), or -1
		private int[]? secondMouth;
		private static readonly int[] StepX = [1, -1, 0, 0];
		private static readonly int[] StepY = [0, 0, 1, -1];

		private static readonly string[] TextureNames = [
			"TEX_DESERT", "TEX_PLAINS", "TEX_GRASSLAND", "TEX_FOREST", "TEX_HILLS", "TEX_MOUNTAINS",
			"TEX_TUNDRA", "TEX_ARCTIC", "TEX_SWAMP", "TEX_JUNGLE", "TEX_OCEAN"];

		// the objects standing on the land (trees, peaks, hills, rocks...), by name (OBJ_PINE0.png, OBJ_PINE1.png...)
		private readonly Dictionary<string, Texture[]> objects = new();

		/// <summary>
		/// What stands on each terrain: how many objects a square has, and which kinds (picked at random, the same every time)
		/// </summary>
		// how strongly the roll of the ground is shaded: only a little, the hills and mountains themselves are drawn
		private const double GroundRelief = 0.4;

		private sealed record Recipe(int Count, string[] Kinds, bool Grid = false, double Chance = 1.0);

		private static readonly Recipe?[] Recipes = [
			new Recipe(1, ["DUNE", "DESROCK", "CACTUS", "DSTONE", "DRYSHRUB"], Chance: 0.5),       // Desert
			new Recipe(1, ["TUFT", "SHRUB", "FLOWERS", "BROADLEAF", "PEBBLES"], Chance: 0.35),     // Plains
			new Recipe(1, ["FLOWERS", "TUFT", "BUSH", "ROCK"], Chance: 0.3),                       // Grassland
			new Recipe(7, ["BROADLEAF", "BROADLEAF", "PINE", "PINE", "PINE"], true),               // Forest
			new Recipe(1, ["HILL"]),                                                               // Hills
			new Recipe(1, ["PEAK"]),                                                               // Mountains
			new Recipe(2, ["MOSS", "SNOWPINE", "ROCK"], Chance: 0.45),                             // Tundra
			new Recipe(1, ["SNOWDRIFT", "ICECHUNK", "ICE"], Chance: 0.4),                          // Arctic
			new Recipe(4, ["CYPRESS", "REEDS", "REEDS", "LILY"], true),                            // Swamp
			new Recipe(6, ["JUNGLE", "JUNGLE", "JUNGLE", "BROADLEAF"], true),                      // Jungle
		];

		private static readonly string[] ObjectNames = [
			"BROADLEAF", "PINE", "JUNGLE", "CYPRESS", "REEDS", "BUSH", "SNOWPINE", "PEAK", "HILL", "DUNE", "DESROCK", "ICE",
			"BOULDER", "TUFT", "FLOWERS", "ROCK", "PEBBLES", "SHRUB", "DRYSHRUB", "CACTUS", "DSTONE", "MOSS", "SNOWDRIFT",
			"ICECHUNK", "FROZEN", "LILY", "POND", "LOG", "MUSHROOM", "MINE", "FIELD", "PEAKFAR", "FOOT", "HUT", "FISH"];

		// the treasure of each terrain (OBJ_TREASURE5.png: gold in the mountains), where there is a picture of it
		private readonly Texture?[] treasures = new Texture?[12];

		private TerrainRenderer(Texture[] terrain, Texture shallow, Texture beach)
		{
			this.terrain = terrain;
			this.shallow = shallow;
			this.beach = beach;

			for (int i = 0; i < this.treasures.Length; i++)
			{
				this.treasures[i] = LoadTexture($"OBJ_TREASURE{i}");
			}

			foreach (string name in ObjectNames)
			{
				List<Texture> variants = new();

				for (int i = 0; i < 8; i++)
				{
					Texture? texture = LoadTexture($"OBJ_{name}{i}");

					if (texture == null)
						break;

					variants.Add(texture);
				}

				if (variants.Count > 0)
					this.objects[name] = variants.ToArray();
			}

			// the cities: four sizes in three eras, a few of each (OBJ_CITY_A0_0.png, B medieval, M modern), and their
			// walls (OBJ_WALLS_0.png...), with the walls' front part (OBJ_WALLFRONT0.png) when the city stands inside them
			for (int era = 0; era < 3; era++)
			{
				for (int size = 0; size < 4; size++)
				{
					List<Texture> variants = new();

					for (int i = 0; i < 8; i++)
					{
						Texture? texture = LoadTexture($"OBJ_CITY_{"AMB"[era]}{size}_{i}");

						if (texture == null)
							break;

						variants.Add(texture);
					}

					this.cities[(era * 4) + size] = variants.ToArray();
				}
			}

			List<Texture> walls = new();

			for (int i = 0; i < 8 && LoadTexture($"OBJ_WALLS_{i}") is Texture texture; i++)
				walls.Add(texture);

			this.walls = walls.ToArray();
			this.wallFront = LoadTexture("OBJ_WALLFRONT0");
		}

		// the cities' pictures, by era (ancient, modern, medieval) and size (hamlet, village, town, city); empty without the artwork
		private readonly Texture[][] cities = new Texture[12][];
		private readonly Texture[] walls;
		private readonly Texture? wallFront;

		/// <summary>
		/// Whether the artwork draws the cities (then the map shows them as buildings with a banner instead of the original's box)
		/// </summary>
		public bool DrawsCities => this.cities[0].Length > 0;

		/// <summary>
		/// Stands the city's buildings on the square (look, from MapManagement.CityLook: 0 no city, else 1 + walls + 2 x size + 8 x
		/// modern): the picture is picked by where the city is, so it keeps its look while it stays the same size
		/// </summary>
		private void DrawCity(uint[] pixels, int x, int y, int look)
		{
			if (look == 0)
				return;

			look--;
			bool walled = (look & 1) != 0 && this.walls.Length > 0;
			int era = look >> 3;
			bool modern = era == 1;
			int size = (look >> 1) & 3;

			// (without medieval pictures such a city keeps its ancient look)
			if (era == 2 && this.cities[8].Length == 0)
				era = 0;

			// the ancient world's smallest picture (round huts) looks like a tribal hut: a city starts as a village
			int row = (era != 0) ? size : Math.Min(3, size + 1);
			Texture[] choices = this.cities[(era * 4) + row];

			if (choices.Length == 0)
				choices = this.cities[row];

			if (choices.Length == 0)
				return;

			Texture picture = choices[(int)(Hash(x, y, 7) * choices.Length) % choices.Length];

			// within walls the buildings stand a little smaller, so the walls show around them: stone walls in the ancient
			// world, the later forts in the modern one
			double scale = walled ? 0.8 : 1.0;

			if (walled)
				Stand(pixels, this.walls[((modern ? 2 : 0) + (int)(Hash(x, y, 9) * 2.0)) % this.walls.Length], 1.0, Size / 2.0, Size - 2.0);

			DrawShadow(pixels, Size / 2.0, Size - 9.0, picture.Width * scale * 0.45, picture.Width * scale * 0.12);
			Stand(pixels, picture, scale, Size / 2.0, Size - (walled ? 12.0 : 7.0));

			if (walled && this.wallFront is Texture front)
				Stand(pixels, front, 1.0, Size / 2.0, Size - 2.0);
		}

		/// <summary>
		/// Draws a picture scaled, centred on x with its foot at y
		/// </summary>
		private static void Stand(uint[] pixels, Texture picture, double scale, double x, double y)
		{
			int width = (int)Math.Round(picture.Width * scale), height = (int)Math.Round(picture.Height * scale);
			int ox = (int)Math.Round(x - (width / 2.0)), oy = (int)Math.Round(y - height);

			for (int j = Math.Max(0, -oy); j < height && oy + j < Size; j++)
			{
				for (int i = Math.Max(0, -ox); i < width && ox + i < Size; i++)
				{
					uint color = picture.Pixels[(Math.Min(picture.Height - 1, (int)(j / scale)) * picture.Width) + Math.Min(picture.Width - 1, (int)(i / scale))];
					uint alpha = color >> 24;

					if (alpha == 0)
						continue;

					int index = ((oy + j) * Size) + ox + i;
					pixels[index] = (alpha == 255) ? color | 0xff000000 : Mix(pixels[index], color, alpha / 255.0);
				}
			}
		}

		/// <summary>
		/// The renderer, if the custom artwork replaces the terrain and has all the textures; otherwise null.
		/// </summary>
		public static TerrainRenderer? Load()
		{
			if (!CustomAssets.HiResEnabled || !CustomAssets.HasReplacement("TER257.PIC"))
				return null;

			Texture[] terrain = new Texture[TextureNames.Length];

			for (int i = 0; i < TextureNames.Length; i++)
			{
				Texture? texture = LoadTexture(TextureNames[i]);

				if (texture == null)
					return null;

				terrain[i] = texture;
			}

			Texture? shallow = LoadTexture("TEX_SHALLOW");
			Texture? beach = LoadTexture("TEX_BEACH");

			if (shallow == null || beach == null)
				return null;

			return new TerrainRenderer(terrain, shallow, beach);
		}

		private static Texture? LoadTexture(string name)
		{
			uint[]? pixels = CustomAssets.LoadTexture(name, out int width, out int height);

			return (pixels == null) ? null : new Texture { Width = width, Height = height, Pixels = pixels };
		}

		/// <summary>
		/// The high resolution pixels (Size x Size, ARGB) of the map square at x, y; quick: only roughly painted for now
		/// (call Shown with where it is on the screen, so it is replaced when finished)
		/// </summary>
		public uint[] GetSquare(MapManagement map, int x, int y, out bool quick)
		{
			x = map.AdjustXPosition(x);
			StartPainter(map);
			(long, long, long) key = Signature(map, x, y, out int[] wide, out int[] around, out int[] works);
			Painted? done = Volatile.Read(ref this.painted[(y * MapWidth) + x]);
			quick = false;

			if (done != null && done.Key == key && (!done.Quick || (QuickFirst && !this.InFull)))
			{
				quick = done.Quick;
				return done.Pixels;
			}

			FindRiverFlow(map);
			quick = QuickFirst && !this.InFull;
			uint[] pixels = Draw(x, y, around, wide, works, quick, (int)(key.Item3 & 0x1f), (int)((key.Item3 >> 50) & 0x3));
			Volatile.Write(ref this.painted[(y * MapWidth) + x], new Painted(key, pixels, quick));

			return pixels;
		}

		/// <summary>
		/// The square darkened smoothly towards the unexplored squares around it, which are black: unexplored is a bit set for
		/// each neighbour (Neighbours order: north, north east, east, south east, south, south west, west, north west).
		/// The darkness reaches half way into the square from an unexplored side, and as a quarter circle from an unexplored
		/// corner, so the edge of the known world curves rather than stepping square by square.
		/// </summary>
		public static uint[] FadeToUnexplored(uint[] pixels, int unexplored)
		{
			if (unexplored == 0)
				return pixels;

			uint[] faded = new uint[pixels.Length];

			for (int py = 0; py < Size; py++)
			{
				for (int px = 0; px < Size; px++)
				{
					faded[(py * Size) + px] = FadeToUnexplored(pixels[(py * Size) + px], unexplored, px, py);
				}
			}

			return faded;
		}

		/// <summary>
		/// One pixel of a square, at px, py in it, faded to black towards unexplored neighbours (see above)
		/// </summary>
		public static uint FadeToUnexplored(uint pixel, int unexplored, int px, int py)
		{
			float near = DistanceTo(unexplored, px, py);

			if (near >= 1f)
				return pixel;

			float light = near * near * (3f - (2f * near));      // smooth: dark at the edge, full light half way in
			uint r = (uint)(((pixel >> 16) & 0xff) * light), g = (uint)(((pixel >> 8) & 0xff) * light), b = (uint)((pixel & 0xff) * light);

			return (FadeWater(pixel >> 24, light) << 24) | (r << 16) | (g << 8) | b;
		}

		/// <summary>
		/// How far a pixel of a square is from the sides and corners it shares with the given neighbours (a bit each, see
		/// FadeToUnexplored), in half squares: 0 at the side, 1 from the middle on
		/// </summary>
		private static float DistanceTo(int neighbours, int px, int py)
		{
			const float half = Size / 2f;
			float fx = px + 0.5f, fy = py + 0.5f;
			float north = fy / half, south = (Size - fy) / half, west = fx / half, east = (Size - fx) / half;
			float near = 1f;

			if ((neighbours & 0x01) != 0) near = Math.Min(near, north);
			if ((neighbours & 0x04) != 0) near = Math.Min(near, east);
			if ((neighbours & 0x10) != 0) near = Math.Min(near, south);
			if ((neighbours & 0x40) != 0) near = Math.Min(near, west);
			if ((neighbours & 0x02) != 0) near = Math.Min(near, MathF.Sqrt((north * north) + (east * east)));
			if ((neighbours & 0x08) != 0) near = Math.Min(near, MathF.Sqrt((south * south) + (east * east)));
			if ((neighbours & 0x20) != 0) near = Math.Min(near, MathF.Sqrt((south * south) + (west * west)));
			if ((neighbours & 0x80) != 0) near = Math.Min(near, MathF.Sqrt((north * north) + (west * west)));

			return near;
		}

		// the light on explored land that nobody sees now
		private const float UnseenLight = 0.55f;
		private static readonly float[]?[] lights = new float[]?[256];

		/// <summary>
		/// The light on each pixel of a square that is not seen now: low, and rising to full light towards the neighbours that are
		/// seen (a bit each, see FadeToUnexplored)
		/// </summary>
		public static float[] LightOf(int seenNeighbours)
		{
			float[]? light = lights[seenNeighbours];

			if (light == null)
			{
				light = new float[Size * Size];

				for (int i = 0; i < light.Length; i++)
				{
					float near = 1f - DistanceTo(seenNeighbours, i % Size, i / Size);
					light[i] = UnseenLight + ((1f - UnseenLight) * near * near * (3f - (2f * near)));
				}

				lights[seenNeighbours] = light;
			}

			return light;
		}

		/// <summary>
		/// A pixel in less light, a little bluer, and its water (the alpha byte, see Wet) calmer
		/// </summary>
		public static uint Dim(uint pixel, float light)
		{
			uint r = (uint)(((pixel >> 16) & 0xff) * light);
			uint g = (uint)(((pixel >> 8) & 0xff) * light);
			uint b = (uint)((pixel & 0xff) * (1f - ((1f - light) * 0.85f)));

			return (FadeWater(pixel >> 24, light) << 24) | (r << 16) | (g << 8) | b;
		}

		/// <summary>
		/// A square's pixels in the given light (see LightOf)
		/// </summary>
		public static uint[] Dim(uint[] pixels, float[]? light)
		{
			if (light == null)
				return pixels;

			uint[] dimmed = new uint[pixels.Length];

			for (int i = 0; i < pixels.Length; i++)
				dimmed[i] = Dim(pixels[i], light[i]);

			return dimmed;
		}

		/// <summary>
		/// The water mark (an alpha byte, see Wet) of a pixel faded to the unexplored dark: the water moves less as the light
		/// goes, so the dark edge stays still; the sea stays sea (a mark of at least 1), so its surf does not take it for a shore
		/// </summary>
		private static uint FadeWater(uint alpha, float light)
		{
			int mark = 255 - (int)alpha;

			if (mark == 0)
				return alpha;

			if (mark < 128)
				return (uint)(255 - Math.Max(1, (int)MathF.Round(mark * light)));

			int level = (int)MathF.Round(((mark - 128) & 31) * light);
			return (uint)(255 - ((mark & ~31) | level));
		}

		/// <summary>
		/// A roughly painted square has been put on the screen: the painter finishes those first and swaps them in, all at once
		/// </summary>
		public void Shown(int x, int y, GBitmap screen, int screenX, int screenY, uint[] pixels, int unexplored, float[]? light)
		{
			lock (this.shown)
			{
				this.shown.RemoveAll(item => item.Screen == screen && item.ScreenX == screenX && item.ScreenY == screenY);
				this.shown.Add(new ShownSquare(x, y, screen, screenX, screenY, pixels, unexplored, light));
			}

			this.wake.Set();
		}

		/// <summary>
		/// The whole view is about to be drawn again: nothing on it waits for a finished picture any more
		/// </summary>
		public void ForgetShown()
		{
			lock (this.shown)
			{
				this.shown.Clear();
			}
		}

		/// <summary>
		/// Stops the painter (a new game has its own renderer)
		/// </summary>
		public void Stop()
		{
			this.stopping = true;
			this.wake.Set();
		}

		/// <summary>
		/// What a square shows: the terrain of the 5 x 5 squares around it (its neighbours' objects reach into it,
		/// and where they stand depends on their own neighbours), the improvements of the 3 x 3 (roads join their neighbours),
		/// and where it is (the textures run on across the map)
		/// </summary>
		private (long, long, long) Signature(MapManagement map, int x, int y, out int[] wide, out int[] around, out int[] works)
		{
			wide = new int[25];
			long first = 0;     // the first 12 squares (12^12 < 2^44)
			long second = 0;    // the other 13 (12^13 < 2^47), then the position above them

			for (int k = 0; k < 25; k++)
			{
				int type = TerrainAt(map, x + (k % 5) - 2, y + (k / 5) - 2);
				wide[k] = type;

				if (k < 12)
					first = (first * 12) + type;
				else
					second = (second * 12) + type;
			}

			around = Around(wide, 0, 0);
			works = new int[9];
			long third = 0;

			for (int k = 0; k < 9; k++)
			{
				// nothing is built on the sea (a saved game or a test may still mark a sea square)
				works[k] = (around[k] == (int)TerrainTypeEnum.Water) ? 0 : (int)map.ShownImprovements(x + (k % 3) - 1, y + (k / 3) - 1);
				third = (third << 5) | (long)Compact(works[k]);
				works[k] |= SitesAt(map, x + (k % 3) - 1, y + (k / 3) - 1, around[k]);
			}

			// how the city on the square looks (the last 5 bits, read back by Draw)
			third = (third << 5) | (long)map.CityLook(x, y);

			// the age of the roads, above them (only where there are any, so other squares are not painted again)
			if (Array.Exists(works, work => (work & (RoadWork | RailWork)) != 0))
				third |= (long)map.RoadAge() << 50;

			// and the huts, which are gone once visited
			for (int k = 0; k < 9; k++)
			{
				if ((works[k] & HutSite) != 0)
					third |= 1L << (52 + k);
			}

			return (first, second | ((((long)y << 7) | (long)x) << 47), third);
		}

		private void StartPainter(MapManagement map)
		{
			if (this.painter != null)
				return;

			this.painter = new Thread(() => Paint(map)) { IsBackground = true, Name = "Map painter", Priority = ThreadPriority.BelowNormal };
			this.painter.Start();
		}

		/// <summary>
		/// The painter: over and over, finishes the roughly painted squares on the screen, then paints the explored squares and their surroundings
		/// that are not ready, nearest the middle of the view first; when all are ready it waits for a change
		/// </summary>
		private void Paint(MapManagement map)
		{
			OpenCiv1Game game = map.Game;
			List<(int Distance, int X, int Y)> todo = new();
			bool[] near = new bool[MapWidth * MapHeight];
			System.Diagnostics.Stopwatch busy = new();
			int count = 0;

			try
			{
				while (!this.stopping)
				{
					// first the rough squares on the screen (not while the game still draws them); when all have their finished
					// pictures these go on the screen together, or they would be seen to change one after the other
					ShownSquare? next;
					ShownSquare[]? ready = null;

					lock (this.shown)
					{
						next = this.shown.Find(item => item.Finished == null);

						if (next == null && this.shown.Count > 0 && !game.IsDrawingMap)
						{
							ready = this.shown.ToArray();
							this.shown.Clear();
						}
					}

					if (next != null)
					{
						busy.Start();
						next.Finished = Dim(FadeToUnexplored(Finish(map, next.X, next.Y), next.Unexplored), next.Light);
						busy.Stop();
						count++;
						continue;
					}

					if (ready != null)
					{
						lock (OpenCiv1Game.GraphicsLock)
						{
							foreach (ShownSquare square in ready)
							{
								square.Screen.ReplaceHiResRegion(square.ScreenX, square.ScreenY, 16, 16, square.Pixels, square.Finished!);
							}
						}

						continue;
					}

					// then the explored squares that are not ready, and those a unit may explore next (two squares further), nearest
					// the active unit or else the middle of the view first
					todo.Clear();
					int middleX = game.Var_d4cc_MapViewX + OpenCiv1Game.MapViewMiddle;
					int middleY = game.Var_d75e_MapViewY + 6;
					bool all = game.GlobalPreferences.Debug.DebugMode;
					int mask = 1 << (game.GameData.IsBigGame ? game.GameData.HumanPlayerID : game.GameData.HumanPlayerID & 7);
					GPoint focus = game.MapFocus;

					if (focus.X >= 0 && focus.Y >= 0)
					{
						middleX = focus.X;
						middleY = focus.Y;
					}

					Array.Clear(near);

					for (int y = 0; y < MapHeight; y++)
					{
						for (int x = 0; x < MapWidth; x++)
						{
							if ((game.GameData.MapVisibility[x, y] & mask) == 0)
								continue;

							for (int k = 0; k < 25; k++)
							{
								int nearY = y + (k / 5) - 2;

								if (nearY >= 0 && nearY < MapHeight)
									near[(nearY * MapWidth) + ((x + (k % 5) - 2 + MapWidth) % MapWidth)] = true;
							}
						}
					}

					for (int y = 0; y < MapHeight; y++)
					{
						for (int x = 0; x < MapWidth; x++)
						{
							if (!all && !near[(y * MapWidth) + x])
								continue;

							Painted? done = Volatile.Read(ref this.painted[(y * MapWidth) + x]);

							if (done != null && !done.Quick && done.Key == Signature(map, x, y, out _, out _, out _))
								continue;

							int dx = Math.Abs(x - middleX) % MapWidth;
							dx = Math.Min(dx, MapWidth - dx);
							todo.Add(((dx * dx) + ((y - middleY) * (y - middleY)), x, y));
						}
					}

					if (todo.Count == 0)
					{
						if (count > 0)
						{
							Console.WriteLine($"OpenCiv1 map painter: {count} squares in {busy.Elapsed.TotalSeconds:F1} s");
							count = 0;
							busy.Reset();
						}

						this.wake.WaitOne(1000);
						continue;
					}

					todo.Sort();

					// a few at a time, then look again (the view may have moved, or a square been shown roughly)
					for (int i = 0; i < Math.Min(todo.Count, 16) && !this.stopping; i++)
					{
						busy.Start();
						Finish(map, todo[i].X, todo[i].Y);
						busy.Stop();
						count++;

						lock (this.shown)
						{
							if (this.shown.Count > 0)
								break;
						}
					}
				}
			}
			catch (Exception e)
			{
				// the painter only paints ahead: without it, squares are painted when they are drawn
				Console.WriteLine($"OpenCiv1 map painter stopped: {e.Message}");
			}
		}

		/// <summary>
		/// Paints a square in full (unless it is ready) and keeps it
		/// </summary>
		private uint[] Finish(MapManagement map, int x, int y)
		{
			(long, long, long) key = Signature(map, x, y, out int[] wide, out int[] around, out int[] works);
			Painted? done = Volatile.Read(ref this.painted[(y * MapWidth) + x]);

			if (done != null && !done.Quick && done.Key == key)
				return done.Pixels;

			FindRiverFlow(map);
			uint[] pixels = Draw(x, y, around, wide, works, false, (int)(key.Item3 & 0x1f), (int)((key.Item3 >> 50) & 0x3));
			Volatile.Write(ref this.painted[(y * MapWidth) + x], new Painted(key, pixels, false));

			return pixels;
		}

		private const int River = (int)TerrainTypeEnum.River;

		private static int TerrainAt(MapManagement map, int x, int y)
		{
			TerrainTypeEnum type = map.GetTerrainType(map.AdjustXPosition(x), Math.Clamp(y, 0, 49));

			return Math.Clamp((int)type, 0, River);
		}

		/// <summary>
		/// The land texture of a terrain (a river square is grassland with a river on it)
		/// </summary>
		private static int LandOf(int type) => (type == River) ? (int)TerrainTypeEnum.Grassland : type;

		/// <summary>
		/// Works out where every river runs: from the sea up each river (a breadth first search), so each river square
		/// runs on to the neighbour it was reached from. The rivers become trees that never loop back on themselves.
		/// A river that reaches no sea runs into the square where its search started (a lake).
		/// </summary>
		private void FindRiverFlow(MapManagement map)
		{
			lock (this.flowLock)
			{
				if (this.flow == null)
					FindRiverFlowOnce(map);
			}
		}

		/// <summary>
		/// Another map is played from now on: its rivers run elsewhere, and nothing painted before is of use
		/// </summary>
		public void ForgetMap(MapManagement map)
		{
			ForgetShown();

			// (found again at once, not only forgotten: the painter in the background may be using it)
			lock (this.flowLock)
			{
				FindRiverFlowOnce(map);
			}

			for (int i = 0; i < this.painted.Length; i++)
			{
				Volatile.Write(ref this.painted[i], null);
			}
		}

		private void FindRiverFlowOnce(MapManagement map)
		{
			const int Width = 80, Height = 50;
			int[] flow = new int[Width * Height];
			int[] drained = new int[Width * Height];
			Array.Fill(flow, -1);
			bool[] reached = new bool[Width * Height];
			List<int> order = new();
			Queue<int> queue = new();

			bool IsRiver(int x, int y) => y >= 0 && y < Height && map.GetTerrainType(map.AdjustXPosition(x), y) == TerrainTypeEnum.River;
			bool IsSea(int x, int y) => y >= 0 && y < Height && map.GetTerrainType(map.AdjustXPosition(x), y) == TerrainTypeEnum.Water;

			// the river mouths first, then any river left over (one reaching no sea)
			for (int pass = 0; pass < 2; pass++)
			{
				for (int y = 0; y < Height; y++)
				{
					for (int x = 0; x < Width; x++)
					{
						int index = (y * Width) + x;

						if (reached[index] || !IsRiver(x, y))
							continue;

						if (pass == 0)
						{
							for (int d = 0; d < 4; d++)
							{
								if (IsSea(x + StepX[d], y + StepY[d]))
								{
									flow[index] = d;
									break;
								}
							}

							if (flow[index] < 0)
								continue;
						}

						reached[index] = true;
						queue.Enqueue(index);

						while (queue.Count > 0)
						{
							int current = queue.Dequeue();
							order.Add(current);
							int cx = current % Width;
							int cy = current / Width;

							for (int d = 0; d < 4; d++)
							{
								int nx = map.AdjustXPosition(cx + StepX[d]);
								int ny = cy + StepY[d];

								if (!IsRiver(nx, ny) || reached[(ny * Width) + nx])
									continue;

								int next = (ny * Width) + nx;
								reached[next] = true;
								flow[next] = d ^ 1;     // back towards the square it was reached from
								queue.Enqueue(next);
							}
						}
					}
				}
			}

			// each river square drains itself and everything upstream of it
			for (int i = order.Count - 1; i >= 0; i--)
			{
				int index = order[i];
				drained[index] += 1;

				if (flow[index] >= 0)
				{
					int nx = map.AdjustXPosition((index % Width) + StepX[flow[index]]);
					int ny = (index / Width) + StepY[flow[index]];

					if (ny >= 0 && ny < Height && IsRiver(nx, ny))
						drained[(ny * Width) + nx] += drained[index];
				}
			}

			int[] secondMouth = new int[Width * Height];
			Array.Fill(secondMouth, -1);

			foreach (int index in order)
			{
				if (drained[index] > 1)
					continue;

				for (int d = 0; d < 4; d++)
				{
					if (d != flow[index] && IsSea((index % Width) + StepX[d], (index / Width) + StepY[d]))
						secondMouth[index] = d;
				}
			}

			this.secondMouth = secondMouth;
			this.flow = flow;
			this.drained = drained;
		}

		/// <summary>
		/// The 3 x 3 squares around square (dx, dy) of the 5 x 5 block
		/// </summary>
		private static int[] Around(int[] wide, int dx, int dy)
		{
			int[] around = new int[9];

			for (int j = -1; j <= 1; j++)
			{
				for (int i = -1; i <= 1; i++)
				{
					around[((j + 1) * 3) + i + 1] = wide[((dy + j + 2) * 5) + dx + i + 2];
				}
			}

			return around;
		}

		private const int CityWork = (int)TerrainImprovementFlagsEnum.City;
		private const int IrrigationWork = (int)TerrainImprovementFlagsEnum.Irrigation;
		private const int MineWork = (int)TerrainImprovementFlagsEnum.Mines;
		private const int RoadWork = (int)TerrainImprovementFlagsEnum.Road;
		private const int RailWork = (int)TerrainImprovementFlagsEnum.RailRoad;

		// what stands on a clearing of its own in the square, kept beside the improvements
		private const int HutSite = 0x10000;
		private const int TreasureSite = 0x20000;

		/// <summary>
		/// True if the renderer draws the huts itself, as part of the land
		/// </summary>
		public bool DrawsHuts => this.objects.ContainsKey("HUT");

		/// <summary>
		/// True if the renderer draws the treasure of this terrain itself, as part of the land
		/// </summary>
		public bool DrawsTreasure(int terrain) => terrain >= 0 && terrain < this.treasures.Length && (this.treasures[terrain] != null ||
			(terrain == (int)TerrainTypeEnum.Water && this.objects.ContainsKey("FISH")));

		/// <summary>
		/// The hut and the treasure the player can see on a square
		/// </summary>
		private int SitesAt(MapManagement map, int x, int y, int terrain)
		{
			if (y < 0 || y >= MapHeight || (terrain == (int)TerrainTypeEnum.Water && !DrawsTreasure(terrain)))
				return 0;

			int sites = 0;
			x = map.AdjustXPosition(x);

			if (this.DrawsHuts && map.IsExplored(x, y) && map.F0_2aea_1894_CellHasMinorTribeHut(x, y, (TerrainTypeEnum)terrain))
				sites |= HutSite;

			// (never asking whether it is explored: treasures do not change, so they are not in the signature, and a square
			// painted ahead, before it was explored, would be left without its treasure)
			if (DrawsTreasure(terrain) && map.F0_2aea_1836_CellHasSpecialResource(x, y))
				sites |= TreasureSite;

			return sites;
		}

		/// <summary>
		/// The five improvement flags the picture depends on, in five bits
		/// </summary>
		private static int Compact(int works) => ((works & 0xf) | ((works & RailWork) != 0 ? 0x10 : 0)) & 0x1f;

		private uint[] Draw(int x, int y, int[] around, int[] wide, int[] works, bool quick, int city, int roadAge)
		{
			uint[] pixels = new uint[Size * Size];
			int water = (int)TerrainTypeEnum.Water;

			// everything that changes slowly across the square (the coast, the blend of the terrains, the roll of hills, the light)
			// is worked out every few pixels and filled in between; only the textures and the fine details are per pixel
			const int Step = 4;
			const int Grid = (Size / Step) + 1;
			const int Types = 10;
			bool anyWater = Array.IndexOf(wide, water) >= 0;
			bool allWater = Array.TrueForAll(wide, type => type == water);
			int only = LandOf(around[4]);
			bool uniform = !anyWater && Array.TrueForAll(around, type => LandOf(type) == only);
			double[] landGrid = new double[Grid * Grid];
			double[] distanceGrid = new double[Grid * Grid];
			double[] shadeGrid = new double[Grid * Grid];
			double[] reliefGrid = new double[Grid * Grid];
			double[]? weightGrid = uniform ? null : new double[Grid * Grid * Types];
			Span<double> weights = stackalloc double[Types];
			bool[] onLand = new bool[Size * Size];

			for (int k = 0; k < Grid * Grid; k++)
			{
				double gx = (x * Size) + ((k % Grid) * Step);
				double gy = (y * Size) + ((k / Grid) * Step);

				if (anyWater && !allWater)
				{
					landGrid[k] = Landness(gx, gy, x, y, wide, water, out distanceGrid[k]);
				}
				else
				{
					landGrid[k] = allWater ? 0.0 : 1.0;
					distanceGrid[k] = 1000.0;
				}

				// gentle light and shade over large areas, so a wide region of one terrain does not look flat; on land, the
				// lie of the land lit from the upper left (ranges of hills and mountains, the slope down to the sea)
				double shading = Noise(gx / 190.0, gy / 190.0, 9);

				// (the last column goes over into the first, see Sample)
				if (x == MapWidth - 1)
					shading += (Noise((gx - (MapWidth * Size)) / 190.0, gy / 190.0, 9) - shading) * Math.Clamp((gx - (x * Size)) / Size, 0.0, 1.0);

				shadeGrid[k] = 0.92 + (shading * 0.16);

				if (landGrid[k] > 0.0)
					shadeGrid[k] *= 1.0 + ((Lie(gx, gy, x, y, wide) - 1.0) * landGrid[k] * GroundRelief);
				double relief;

				if (uniform)
				{
					relief = (only == (int)TerrainTypeEnum.Hills) ? 1.0 : (only == (int)TerrainTypeEnum.Mountains) ? 1.6 : 0.0;
				}
				else
				{
					// the border between squares wanders: the point is moved by smooth noise before its square is looked up
					double jx = gx + ((Noise(gx / 41.0, gy / 41.0, 1) - 0.5) * 46.0) + ((Noise(gx / 11.0, gy / 11.0, 2) - 0.5) * 12.0);
					double jy = gy + ((Noise(gx / 41.0, gy / 41.0, 3) - 0.5) * 46.0) + ((Noise(gx / 11.0, gy / 11.0, 4) - 0.5) * 12.0);
					relief = LandWeights(around, x, y, jx, jy, water, weights);
					weights.CopyTo(weightGrid.AsSpan(k * Types, Types));
				}

				// hills and mountains: the ground rolls, lit from the upper left like the rest of the artwork
				reliefGrid[k] = (relief > 0.0) ? 1.0 + ((Relief(gx, gy, relief) - 1.0) * GroundRelief) : 1.0;
			}

			// painted roughly: one colour every few pixels, blended in between (the details on top are drawn as usual)
			uint[]? colorGrid = null;

			if (quick)
			{
				colorGrid = new uint[Grid * Grid];

				for (int k = 0; k < Grid * Grid; k++)
				{
					if (weightGrid != null)
						weightGrid.AsSpan(k * Types, Types).CopyTo(weights);

					colorGrid[k] = Sample((x * Size) + ((k % Grid) * Step), (y * Size) + ((k / Grid) * Step), x, y, around,
						landGrid[k], distanceGrid[k], uniform ? only : -1, weights, shadeGrid[k], reliefGrid[k], water);
				}
			}

			for (int j = 0; j < Size; j++)
			{
				for (int i = 0; i < Size; i++)
				{
					double fx = (i + 0.5) / Step;
					double fy = (j + 0.5) / Step;
					int g0 = Math.Min((int)fx, Grid - 2);
					int h0 = Math.Min((int)fy, Grid - 2);
					fx -= g0;
					fy -= h0;
					int k = (h0 * Grid) + g0;
					double land = Bilinear(landGrid, k, Grid, fx, fy);
					onLand[(j * Size) + i] = land >= 0.5;

					if (colorGrid != null)
					{
						pixels[(j * Size) + i] = Mix(Mix(colorGrid[k], colorGrid[k + 1], fx), Mix(colorGrid[k + Grid], colorGrid[k + Grid + 1], fx), fy);

						// the sea is marked as sea (still, see Wet), or the surf would take this square for land beside a finished one
						if (land < 0.5)
							pixels[(j * Size) + i] = (pixels[(j * Size) + i] & 0xffffff) | 0xfe000000;

						continue;
					}

					double distance = Bilinear(distanceGrid, k, Grid, fx, fy);

					if (weightGrid != null)
					{
						for (int t = 0; t < Types; t++)
						{
							weights[t] = BilinearOf(weightGrid, k, Grid, Types, t, fx, fy);
						}
					}

					pixels[(j * Size) + i] = Sample((x * Size) + i + 0.5, (y * Size) + j + 0.5, x, y, around, land, distance,
						uniform ? only : -1, weights, Bilinear(shadeGrid, k, Grid, fx, fy), Bilinear(reliefGrid, k, Grid, fx, fy), water);
				}
			}

			DrawIrrigation(pixels, x, y, works, around[4]);
			DrawRoads(pixels, onLand, x, y, works, roadAge);
			DrawMine(pixels, x, y, works[4]);

			uint[]? bare = anyWater ? (uint[])pixels.Clone() : null;

			DrawObjects(pixels, x, y, wide, works);
			DrawCity(pixels, x, y, city);

			// a tree or a shadow over the sea is no shore: the sea under it stays marked, but still (see Wet)
			for (int i = 0; bare != null && i < pixels.Length; i++)
			{
				if ((bare[i] >> 24) is > 127 and < 255 && (pixels[i] >> 24) == 255)
					pixels[i] = (pixels[i] & 0xffffff) | 0xfe000000;
			}

			Soften(pixels);

			return pixels;
		}

		private readonly record struct Placed(double X, double Y, Texture Picture, bool Shadow = true);

		/// <summary>
		/// Stands the objects of this square and of its neighbours on the picture, back to front, each with a soft shadow.
		/// An object belongs to one square but may reach into the next, so every square draws its neighbours' objects too.
		/// </summary>
		private void DrawObjects(uint[] pixels, int x, int y, int[] wide, int[] works)
		{
			if (this.objects.Count == 0)
				return;

			List<Placed> placed = new();

			for (int j = -1; j <= 1; j++)
			{
				for (int i = -1; i <= 1; i++)
				{
					int[] around = Around(wide, i, j);
					int work = works[((j + 1) * 3) + i + 1];

					PlaceSite(placed, x + i, y + j, around[4], work);

					// nothing grows on fields, roads, mines or cities
					if ((work & Worked) != 0)
						continue;

					if (around[4] == (int)TerrainTypeEnum.Mountains && this.objects.ContainsKey("PEAKFAR"))
					{
						PlaceMountains(placed, x, y, i, j, around, works);
						continue;
					}

					// (trees leave a clearing around a hut or a treasure, also those of the square below, which would hide it)
					bool site = (work & (HutSite | TreasureSite)) != 0;
					bool siteAbove = j >= 0 && (works[(j * 3) + i + 1] & (HutSite | TreasureSite)) != 0;

					PlaceObjects(placed, x + i, y + j, around, site, siteAbove);
				}
			}

			placed.Sort((a, b) => a.Y.CompareTo(b.Y));
			double left = x * Size;
			double top = y * Size;

			foreach (Placed item in placed)
			{
				Texture picture = item.Picture;
				int ox = (int)Math.Round(item.X - left - (picture.Width / 2.0));
				int oy = (int)Math.Round(item.Y - top - picture.Height);

				if (item.Shadow)
					DrawShadow(pixels, item.X - left, item.Y - top - 1.0, picture.Width * 0.46, Math.Max(2.0, picture.Width * 0.14));

				for (int j = Math.Max(0, -oy); j < picture.Height && oy + j < Size; j++)
				{
					for (int i = Math.Max(0, -ox); i < picture.Width && ox + i < Size; i++)
					{
						uint color = picture.Pixels[(j * picture.Width) + i];
						uint alpha = color >> 24;

						if (alpha == 0)
							continue;

						int index = ((oy + j) * Size) + ox + i;
						pixels[index] = (alpha == 255) ? color | 0xff000000 : Mix(pixels[index], color, alpha / 255.0);
					}
				}
			}
		}

		private const int Worked = CityWork | IrrigationWork | MineWork | RoadWork | RailWork;

		/// <summary>
		/// The hut and the treasure of a square: they stand on the ground at its front, before the trees and peaks behind them
		/// </summary>
		private void PlaceSite(List<Placed> placed, int x, int y, int terrain, int work)
		{
			if ((work & CityWork) != 0)
				return;

			bool both = (work & (HutSite | TreasureSite)) == (HutSite | TreasureSite);

			if ((work & TreasureSite) != 0 && terrain == (int)TerrainTypeEnum.Water && this.objects.TryGetValue("FISH", out Texture[]? fish))
			{
				// fish jump or swim in groups of several kinds, here and there in their square. The special squares lie in a regular
				// pattern, one in each block of 4 x 4: the kinds follow the blocks, so that no two neighbours are alike
				int kind = ((x / 4) * 2) + ((y / 4) * 3);

				placed.Add(new Placed((x * Size) + 32.0 + ((Hash(x, y, 71) - 0.5) * 12.0), (y * Size) + 50.0 + ((Hash(x, y, 72) - 0.5) * 14.0),
					fish[kind % fish.Length], false));
			}
			else if ((work & TreasureSite) != 0 && this.treasures[terrain] is Texture treasure)
				placed.Add(new Placed((x * Size) + (both ? 18.0 : 32.0), (y * Size) + 57.0, treasure));

			if ((work & HutSite) != 0 && this.objects.TryGetValue("HUT", out Texture[]? huts))
				placed.Add(new Placed((x * Size) + (both ? 42.0 : 32.0), (y * Size) + 58.0, huts[0]));
		}

		/// <summary>
		/// The peaks of the square i, j squares from x, y: one in its middle, and between it and the mountains beside and below it
		/// others, so that neighbours join into one range. Rocks and small pines stand along the foot of a range, where the
		/// drawn mountain meets the ground. A hut or a treasure has a clear place, with a smaller peak behind it.
		/// </summary>
		private void PlaceMountains(List<Placed> placed, int x, int y, int i, int j, int[] around, int[] works)
		{
			int mountains = (int)TerrainTypeEnum.Mountains, water = (int)TerrainTypeEnum.Water;
			int sx = x + i, sy = y + j;
			double left = sx * Size, top = sy * Size;
			bool site = (works[((j + 1) * 3) + i + 1] & (HutSite | TreasureSite)) != 0;

			bool Free(int di, int dj) => i + di <= 1 && j + dj <= 1 && around[((dj + 1) * 3) + di + 1] == mountains &&
				(works[((j + dj + 1) * 3) + i + di + 1] & (Worked | HutSite | TreasureSite)) == 0;

			void Add(string kind, int salt, double u, double v, bool shadow)
			{
				Texture[] variants = this.objects[kind];
				Texture picture = variants[(int)(Hash(sx, sy, salt) * variants.Length) % variants.Length];

				if (OnLand(sx, sy, around, u, v, picture.Width * 0.45, water))
					placed.Add(new Placed(left + u, top + v, picture, shadow));
				else if (kind != "FOOT" && this.objects.TryGetValue("BOULDER", out Texture[]? small) && OnLand(sx, sy, around, u, v, small[0].Width * 0.45, water))
					placed.Add(new Placed(left + u, top + v, small[0]));
			}

			if (site)
			{
				Add("PEAKFAR", 120, 32.0, 36.0, false);
				return;
			}

			// (below a hut or a treasure the peak is a smaller one, which does not hide it)
			bool siteAbove = j >= 0 && (works[(j * 3) + i + 1] & (HutSite | TreasureSite)) != 0;
			double foot = 50.0 + ((Hash(sx, sy, 61) - 0.5) * 6.0);
			Add(siteAbove ? "PEAKFAR" : "PEAK", 120, 32.0 + ((Hash(sx, sy, 41) - 0.5) * 8.0), foot, false);

			// (only squares that are seen whole from here are asked; what stands further off does not reach into the picture)
			if (Free(1, 0))
			{
				if (!siteAbove && (j < 0 || (works[(j * 3) + i + 2] & (HutSite | TreasureSite)) == 0))
					Add("PEAKFAR", 121, 64.0 + ((Hash(sx, sy, 42) - 0.5) * 8.0), 35.0 + ((Hash(sx, sy, 62) - 0.5) * 6.0), false);

				if (Free(0, 1) && Free(1, 1))
					Add("PEAK", 122, 64.0 + ((Hash(sx, sy, 43) - 0.5) * 10.0), 82.0 + ((Hash(sx, sy, 63) - 0.5) * 6.0), false);
			}

			if (!this.objects.ContainsKey("FOOT"))
				return;

			for (int k = 0; k < 5; k++)
			{
				if (Hash(sx, sy, 150 + k) < 0.85)
				{
					// (along the base of the peak, which curves: its middle is nearer than its ends)
					double u = 4.0 + (k * 14.0) + ((Hash(sx, sy, 160 + k) - 0.5) * 8.0);
					double v = foot + 3.0 - (Math.Abs(u - 32.0) * 0.16) + ((Hash(sx, sy, 170 + k) - 0.5) * 4.0);

					Add("FOOT", 180 + k, u, v, true);
				}
			}
		}

		/// <summary>
		/// The objects of the square at world position x, y (around: its terrain and its neighbours'), where they stand in the world;
		/// with a hut or a treasure (site) on it or in the square above its front or back is left free
		/// </summary>
		private void PlaceObjects(List<Placed> placed, int x, int y, int[] around, bool site, bool siteAbove)
		{
			int type = around[4];

			if (type >= Recipes.Length || Recipes[type] is not Recipe recipe)
				return;

			int water = (int)TerrainTypeEnum.Water;
			int count = recipe.Count;

			for (int k = 0; k < count; k++)
			{
				if (Hash(x, y, 20 + k) >= recipe.Chance)
					continue;

				double u, v;

				if (recipe.Grid)
				{
					// woods: spread over a jittered 3 x 3 grid so the trees neither clump nor line up
					int cell = (int)(Hash(x, y, 40 + k) * 9.0) % 9;
					u = 10.0 + ((cell % 3) * 22.0) + ((Hash(x, y, 60 + k) - 0.5) * 14.0);
					v = 14.0 + ((cell / 3) * 20.0) + ((Hash(x, y, 80 + k) - 0.5) * 12.0);
				}
				else
				{
					u = 12.0 + (Hash(x, y, 40 + k) * 40.0);
					v = 16.0 + (Hash(x, y, 60 + k) * 40.0);
				}

				// a big landform stands in the middle of its square
				string kind = recipe.Kinds[(int)(Hash(x, y, 100 + k) * recipe.Kinds.Length) % recipe.Kinds.Length];

				if (kind is "PEAK" or "HILL")
				{
					if (k > 0)
						continue;

					u = 32.0 + ((Hash(x, y, 41) - 0.5) * 8.0);
					v = 52.0 + ((Hash(x, y, 61) - 0.5) * 6.0);
				}
				else if (k == 0 && type == (int)TerrainTypeEnum.Mountains)
				{
					kind = "PEAK";
					u = 32.0 + ((Hash(x, y, 41) - 0.5) * 8.0);
					v = 52.0 + ((Hash(x, y, 61) - 0.5) * 6.0);
				}

				if (kind == "HILL")
				{
					// (hills lie about, they do not stand in rows; behind a hut or a treasure)
					u = 32.0 + ((Hash(x, y, 41) - 0.5) * 30.0);
					v = site ? 34.0 : 44.0 + ((Hash(x, y, 61) - 0.5) * 30.0);
				}
				else if ((site && v > 24.0 && Math.Abs(u - 32.0) < 30.0) || (siteAbove && v < 34.0 && Math.Abs(u - 32.0) < 26.0))
					continue;

				if (!this.objects.TryGetValue(kind, out Texture[]? variants))
					continue;

				Texture picture = variants[(int)(Hash(x, y, 120 + k) * variants.Length) % variants.Length];

				// nothing stands on the beach or in the sea: both ends of the object's base must be well inside the coast
				// (a peak or hill too wide for a coastal square becomes a boulder or a rock)
				if (!OnLand(x, y, around, u, v, picture.Width * 0.45, water))
				{
					string smaller = (kind == "PEAK") ? "BOULDER" : (kind == "HILL") ? "ROCK" : "";

					if (!this.objects.TryGetValue(smaller, out Texture[]? small))
						continue;

					picture = small[(int)(Hash(x, y, 140 + k) * small.Length) % small.Length];

					if (!OnLand(x, y, around, u, v, picture.Width * 0.45, water))
						continue;
				}
				// (a hill is the ground itself: it throws no shadow under its foot)
				placed.Add(new Placed((x * Size) + u, (y * Size) + v + (k * 0.001), picture, kind != "HILL"));
			}
		}

		/// <summary>
		/// True if the base of an object standing at u, v of square x, y (half as wide as given) is clear of the beach
		/// </summary>
		private static bool OnLand(int x, int y, int[] around, double u, double v, double halfWidth, int water)
		{
			for (int i = -1; i <= 1; i++)
			{
				double px = (x * Size) + u + (i * halfWidth);
				double py = (y * Size) + v;

				if (Landness(px, py, x, y, around, 3, water, out double distance) < 0.5 || distance < 9.0)
					return false;
			}

			return true;
		}

		/// <summary>
		/// Irrigation: a painted field, or without the artwork crop rows inside the square with a little water ditch along one side
		/// </summary>
		private void DrawIrrigation(uint[] pixels, int x, int y, int[] works, int terrain)
		{
			if ((works[4] & IrrigationWork) == 0 || terrain == (int)TerrainTypeEnum.Water)
				return;

			bool across = Hash(x, y, 200) < 0.5;
			// with the artwork the crop goes with the land: wheat on the dry plains, green crops in the grass and by the rivers
			bool wheat = this.objects.ContainsKey("FIELD") ? terrain is (int)TerrainTypeEnum.Plains or (int)TerrainTypeEnum.Desert :
				Hash(x, y, 201) < 0.45;
			uint crop = wheat ? 0xffd2ae4e : 0xff6f9e3c;
			const uint Furrow = 0xff8a6840;
			double[]? banks = (terrain == River) ? DistanceToRiver(pixels, 5) : null;

			// a painted field, some of them the other way round; it goes on into a field next to it
			Texture? field = this.objects.TryGetValue("FIELD", out Texture[]? fields) ? fields[wheat ? fields.Length - 1 : 0] : null;
			bool mirrored = Hash(x, y, 204) < 0.5;
			bool left = (works[3] & IrrigationWork) != 0, right = (works[5] & IrrigationWork) != 0;
			bool above = (works[1] & IrrigationWork) != 0, below = (works[7] & IrrigationWork) != 0;

			for (int j = 0; j < Size; j++)
			{
				for (int i = 0; i < Size; i++)
				{
					double wx = (x * Size) + i;
					double wy = (y * Size) + j;

					// a field with soft, slightly uneven edges
					double edge = Math.Max(Math.Abs(i - 31.5), Math.Abs(j - 31.5)) + ((Noise(wx / 9.0, wy / 9.0, 202) - 0.5) * 6.0);
					double inside = 1.0 - SmoothStep(22.0, 25.0, edge);

					if (field != null)
					{
						double toSide = Math.Max(((i < 32) ? left : right) ? 0.0 : Math.Abs(i - 31.5), ((j < 32) ? above : below) ? 0.0 : Math.Abs(j - 31.5));
						inside = 1.0 - SmoothStep(20.0, 31.0, toSide + ((Noise(wx / 7.0, wy / 7.0, 202) - 0.5) * 12.0));
					}

					// a river runs on through the field, with a strip of its grass on both banks (the original too draws the river
					// over the irrigation)
					if (banks != null)
						inside *= SmoothStep(1.5, 4.0, banks[(j * Size) + i]);

					if (inside <= 0.0)
						continue;

					if (field != null)
					{
						uint painted = field.Pixels[(Math.Min(j, field.Height - 1) * field.Width) + Math.Min(mirrored ? Size - 1 - i : i, field.Width - 1)];
						int at = (j * Size) + i;
						pixels[at] = Mix(pixels[at], Scale(painted, 0.92 + (Noise(wx / 13.0, wy / 13.0, 203) * 0.16)), inside * ((painted >> 24) / 255.0));
						continue;
					}

					double row = Math.Sin((across ? wy : wx) * Math.PI / 3.0);
					uint color = Mix(Furrow, crop, 0.5 + (0.5 * row));
					color = Scale(color, 0.9 + (Noise(wx / 13.0, wy / 13.0, 203) * 0.2));

					// the ditch along the field's top or left side
					double ditch = across ? Math.Abs(j - 9.5) : Math.Abs(i - 9.5);

					if (ditch < 1.6 && edge < 22.0)
						color = Mix(0xff4f8fb0, 0xff9fd0e0, 0.3);

					int index = (j * Size) + i;
					pixels[index] = Mix(pixels[index], color, inside * 0.9);
				}
			}
		}

		/// <summary>
		/// How far each point of a square is from the river painted on it (the water marked in the alpha byte), up to a limit
		/// </summary>
		private static double[] DistanceToRiver(uint[] pixels, int limit)
		{
			double[] distance = new double[Size * Size];
			Array.Fill(distance, limit);

			for (int index = 0; index < pixels.Length; index++)
			{
				if (WetOf(pixels[index]) < 0.05)
					continue;

				int i = index % Size;
				int j = index / Size;

				for (int v = Math.Max(j - limit, 0); v <= Math.Min(j + limit, Size - 1); v++)
				{
					for (int u = Math.Max(i - limit, 0); u <= Math.Min(i + limit, Size - 1); u++)
					{
						double far = Math.Sqrt(((u - i) * (u - i)) + ((v - j) * (v - j)));

						if (far < distance[(v * Size) + u])
							distance[(v * Size) + u] = far;
					}
				}
			}

			return distance;
		}

		/// <summary>
		/// Which of the ways between two squares next to each other (numbers in the 3 x 3 squares of works) are drawn, and
		/// whether as a railroad. The game joins a road to all eight neighbours with one (or with a city); a diagonal step is
		/// left out when the way already turns the corner through a square beside both (as on a real map: no triangles of roads).
		/// </summary>
		private static bool IsWay(int[] works, int from, int to, out bool rail)
		{
			const int Way = RoadWork | RailWork;
			int a = works[from];
			int b = works[to];
			int ai = from % 3, aj = from / 3, bi = to % 3, bj = to / 3;

			rail = ((a | b) & RailWork) != 0 && (a & (RailWork | CityWork)) != 0 && (b & (RailWork | CityWork)) != 0;

			if (((a | b) & Way) == 0 || (a & (Way | CityWork)) == 0 || (b & (Way | CityWork)) == 0)
				return false;

			return ai == bi || aj == bj || ((works[(aj * 3) + bi] | works[(bj * 3) + ai]) & (Way | CityWork)) == 0;
		}

		/// <summary>
		/// Where the way between two squares crosses their border, from the corner of the first one (di, dj: the way to the
		/// second): somewhere near the middle of the side, the same place seen from both squares; or the corner itself
		/// </summary>
		private static (double X, double Y) Crossing(int x, int y, int di, int dj)
		{
			if (di != 0 && dj != 0)
				return ((di + 1) * Size / 2.0, (dj + 1) * Size / 2.0);

			// (the side belongs to the square left of it or above it)
			double place = (Size / 2.0) + ((Hash(((x + Math.Min(di, 0)) + 80) % 80, y + Math.Min(dj, 0), (di != 0) ? 216 : 217) - 0.5) * 22.0);

			return (di != 0) ? ((di + 1) * Size / 2.0, place) : (place, (dj + 1) * Size / 2.0);
		}

		/// <summary>
		/// Roads and railroads. A way comes into a square straight across its side and bends through it to the side it leaves by,
		/// so it winds over the land without a kink from square to square; a third way joins the first two in a fork. A road
		/// with no neighbour is a small clearing. The roads are of an age (MapManagement.RoadAge): dirt tracks, stone, asphalt.
		/// </summary>
		private static void DrawRoads(uint[] pixels, bool[] onLand, int x, int y, int[] works, int age)
		{
			const int Way = RoadWork | RailWork;
			const int Middle = 4;
			List<(double Ax, double Ay, double Bx, double By, double Start, bool Rail)> pieces = new();
			List<(int Di, int Dj, bool Rail)> exits = new();

			for (int n = 0; n < 9; n++)
			{
				if (n != Middle && IsWay(works, Middle, n, out bool rail))
					exits.Add(((n % 3) - 1, (n / 3) - 1, rail));
			}

			// the square's own middle of its ways, not quite in the middle
			(double X, double Y) node = ((Size / 2.0) + ((Hash(x, y, 218) - 0.5) * 16.0), (Size / 2.0) + ((Hash(x, y, 219) - 0.5) * 16.0));

			if (exits.Count == 0)
			{
				if ((works[Middle] & Way) != 0)
					pieces.Add((node.X, node.Y, node.X + 0.01, node.Y, 0.0, (works[Middle] & RailWork) != 0));
			}
			else if (exits.Count == 1)
			{
				Bend(exits[0], null, node);
			}
			else
			{
				// the two that go on most nearly straight are one way; each other one joins it
				int first = 0, second = 1;
				double straightest = 2.0;

				for (int a = 0; a < exits.Count; a++)
				{
					for (int b = a + 1; b < exits.Count; b++)
					{
						double angle = ((exits[a].Di * exits[b].Di) + (exits[a].Dj * exits[b].Dj)) /
							Math.Sqrt(((exits[a].Di * exits[a].Di) + (exits[a].Dj * exits[a].Dj)) * ((exits[b].Di * exits[b].Di) + (exits[b].Dj * exits[b].Dj)));

						if (angle < straightest)
						{
							straightest = angle;
							first = a;
							second = b;
						}
					}
				}

				(double X, double Y) fork = Bend(exits[first], exits[second], node);

				for (int a = 0; a < exits.Count; a++)
				{
					if (a != first && a != second)
						Bend(exits[a], null, fork);
				}
			}

			// a way that passes a corner of this square, between two of its neighbours
			foreach ((int from, int to) in new[] { (1, 3), (1, 5), (3, 7), (5, 7) })
			{
				if (IsWay(works, from, to, out bool rail))
				{
					double cornerX = (((from % 3) + (to % 3)) == 1) ? 0.0 : Size;
					double cornerY = (((from / 3) + (to / 3)) == 1) ? 0.0 : Size;
					double slope = ((from % 3) < (to % 3)) ? 1.0 : -1.0;
					pieces.Add((cornerX - (slope * 9.0), cornerY - 9.0, cornerX + (slope * 9.0), cornerY + 9.0, 0.0, rail));
				}
			}

			if (pieces.Count == 0)
				return;

			// how far each pixel is from the nearest way, how far along it, and on which side
			double[] distance = new double[Size * Size];
			double[] alongWay = new double[Size * Size];
			double[] sideOfWay = new double[Size * Size];
			bool[] onRail = new bool[Size * Size];
			Array.Fill(distance, 1000.0);

			foreach (var piece in pieces)
			{
				const double Reach = 10.0;
				double dx = piece.Bx - piece.Ax;
				double dy = piece.By - piece.Ay;
				double length = Math.Sqrt((dx * dx) + (dy * dy));
				int right = (int)Math.Min(Size - 1, Math.Max(piece.Ax, piece.Bx) + Reach);
				int bottom = (int)Math.Min(Size - 1, Math.Max(piece.Ay, piece.By) + Reach);

				if (length == 0.0)
					continue;

				for (int j = (int)Math.Max(0, Math.Min(piece.Ay, piece.By) - Reach); j <= bottom; j++)
				{
					for (int i = (int)Math.Max(0, Math.Min(piece.Ax, piece.Bx) - Reach); i <= right; i++)
					{
						// the way wobbles a little, like a track worn into the land (a railroad less)
						double wobble = (piece.Rail || age == 2) ? 2.0 : (age == 1) ? 3.0 : 5.0;
						double px = i + 0.5 + ((Noise(((x * Size) + i) / 23.0, ((y * Size) + j) / 23.0, 210) - 0.5) * wobble);
						double py = j + 0.5 + ((Noise(((x * Size) + i) / 23.0, ((y * Size) + j) / 23.0, 211) - 0.5) * wobble);
						double t = Math.Clamp((((px - piece.Ax) * dx) + ((py - piece.Ay) * dy)) / (length * length), 0.0, 1.0);
						double qx = piece.Ax + (t * dx) - px;
						double qy = piece.Ay + (t * dy) - py;
						double d = Math.Sqrt((qx * qx) + (qy * qy));
						int index = (j * Size) + i;

						if (d < distance[index])
						{
							distance[index] = d;
							alongWay[index] = piece.Start + (t * length);
							sideOfWay[index] = ((qx * dy) - (qy * dx)) / length;
							onRail[index] = piece.Rail;
						}
					}
				}
			}

			// the river's water and a few pixels of its banks (where a way crosses it, a bridge spans them)
			bool[] riverNear = new bool[Size * Size];
			const int Banks = 4;

			for (int j = 0; j < Size; j++)
			{
				for (int i = 0; i < Size; i++)
				{
					if (!onLand[(j * Size) + i] || WetOf(pixels[(j * Size) + i]) < 0.05)
						continue;

					for (int v = Math.Max(0, j - Banks); v <= Math.Min(Size - 1, j + Banks); v++)
					{
						for (int u = Math.Max(0, i - Banks); u <= Math.Min(Size - 1, i + Banks); u++)
						{
							riverNear[(v * Size) + u] = true;
						}
					}
				}
			}

			for (int j = 0; j < Size; j++)
			{
				for (int i = 0; i < Size; i++)
				{
					double wx = (x * Size) + i;
					double wy = (y * Size) + j;

					int index = (j * Size) + i;
					uint ground = pixels[index];
					double best = distance[index];
					double along = alongWay[index];
					double side = sideOfWay[index];
					bool rail = onRail[index];

					if (best > 7.0)
						continue;

					if (!onLand[index])
					{
						// where the way crosses a strait of sea between two land squares: a narrow timber bridge
						if (best > 3.0)
							continue;

						uint plank = ((along % 3.0) < 0.6) ? 0xff4a3524 : Scale(0xff8a6644, 0.9 + (Noise(wx / 2.0, wy / 2.0, 214) * 0.2));
						pixels[index] = Mix(plank, Scale(ground, 0.7), SmoothStep(2.2, 3.0, best));
						continue;
					}

					// where the way crosses a river (the water the painter marked in the alpha byte) and its banks: a plank
					// bridge with dark rails along its sides and its shadow on the water, kept still where the water moves
					if (riverNear[index])
					{
						double s = Math.Abs(side);

						if (best > 6.5)
							continue;

						if (s > 5.2)
						{
							if (WetOf(ground) > 0.05)
								pixels[index] = Scale(ground, 0.7 + (0.3 * SmoothStep(5.2, 6.5, s)));

							continue;
						}

						uint deck = ((along % 4.0) < 0.9) ? 0xff5a4130 : Scale(0xffb48a5c, 0.9 + (Noise(wx / 2.0, wy / 2.0, 215) * 0.2));

						if (s > 4.0)
							deck = 0xff3a281b;

						if (!rail && age > 0)
						{
							// a stone bridge with its walls, and later one of concrete
							deck = Scale((age == 1) ? 0xffa39a88 : 0xff5c5d60, 0.88 + (Noise(wx / 1.6, wy / 1.6, 215) * 0.24));

							if (s > 3.9)
								deck = (age == 1) ? 0xff6d6658 : 0xffb9b7ae;
						}

						pixels[index] = deck;
						continue;
					}

					if (!rail && age == 1)
					{
						// laid stones in rows across the road, each a little different, with darker stones along its edges
						double cover = 1.0 - SmoothStep(3.5, 4.6, best + ((Noise(wx / 3.0, wy / 3.0, 221) - 0.5) * 0.8));

						if (cover <= 0.0)
							continue;

						int row = (int)Math.Floor(along / 2.4);
						double across = (side / 2.4) + ((row & 1) * 0.5) + 20.0;
						uint stone = Scale(0xffb3a78f, 0.86 + (Hash((x * 31) + row, (y * 17) + (int)across, 223) * 0.22));

						if (along - (row * 2.4) < 0.7 || across - Math.Floor(across) < 0.25)
							stone = Scale(stone, 0.84);

						if (Math.Abs(side) > 2.9)
							stone = Scale(stone, 0.80);

						pixels[index] = Mix(Scale(ground, 1.0 - (0.3 * cover)), stone, cover * 0.96);
					}
					else if (!rail && age == 2)
					{
						// asphalt between pale edges on a strip of gravel, with a broken line along its middle
						if (best > 6.0)
							continue;

						double s = Math.Abs(side);
						uint gravel = Scale(0xff9c927c, 0.82 + (Noise(wx / 1.8, wy / 1.8, 224) * 0.26));
						uint asphalt = Scale(0xff66666a, 0.92 + (Noise(wx / 2.0, wy / 2.0, 225) * 0.12));

						if (s < 0.75 && (along % 9.0) < 5.0 && best < 1.0)
							asphalt = 0xffd8c690;

						uint surface = Mix(asphalt, gravel, SmoothStep(3.5, 4.2, best));
						pixels[index] = Mix(surface, ground, SmoothStep(4.5, 5.8, best + ((Noise(wx / 3.0, wy / 3.0, 221) - 0.5) * 1.0)));
					}
					else if (!rail)
					{
						// packed earth, of uneven width with ragged edges, with two tracks worn by the wheels and here and there
						// grass between them
						double width = 3.9 + ((Noise(wx / 9.0, wy / 9.0, 220) - 0.5) * 1.6) + ((Noise(wx / 2.5, wy / 2.5, 221) - 0.5) * 1.6);
						double cover = 1.0 - SmoothStep(width - 0.9, width + 1.1, best);

						if (cover <= 0.0)
							continue;

						uint dirt = Scale(0xffcdae85, 0.88 + (Noise(wx / 3.0, wy / 3.0, 212) * 0.2));
						double track = 1.0 - SmoothStep(0.4, 1.2, Math.Abs(Math.Abs(side) - 1.8));
						double grass = (1.0 - SmoothStep(0.5, 1.3, Math.Abs(side))) * SmoothStep(0.45, 0.65, Noise(wx / 7.0, wy / 7.0, 222));
						dirt = Mix(dirt, 0xff86694a, track * 0.6);
						dirt = Mix(dirt, ground, grass * 0.45);
						pixels[index] = Mix(Scale(ground, 1.0 - (0.3 * cover)), dirt, cover * 0.95);
					}
					else
					{
						if (best > 5.0)
							continue;

						// grey ballast, wooden sleepers across and two steel rails
						uint color = Scale(0xff8f8a80, 0.9 + (Noise(wx / 2.0, wy / 2.0, 213) * 0.2));
						double s = Math.Abs(side);

						if (s < 3.6 && (along % 4.0) < 1.5)
							color = 0xff5b4330;

						if (Math.Abs(s - 2.0) < 0.6)
							color = 0xff3e4146;

						pixels[index] = Mix(color, ground, SmoothStep(3.8, 5.0, best));
					}
				}
			}

			// the way from one side of the square to another, or to a point inside it; returns the point halfway
			(double X, double Y) Bend((int Di, int Dj, bool Rail) from, (int Di, int Dj, bool Rail)? to, (double X, double Y) inside)
			{
				const int Steps = 14;
				(double X, double Y) a = Crossing(x, y, from.Di, from.Dj);
				(double X, double Y) b = to is { } side ? Crossing(x, y, side.Di, side.Dj) : inside;
				// (it crosses a side at a right angle, a corner along the diagonal)
				double pull = (to == null) ? 0.4 * Math.Sqrt(((b.X - a.X) * (b.X - a.X)) + ((b.Y - a.Y) * (b.Y - a.Y))) : 25.0;
				(double X, double Y) c = (a.X - (from.Di * pull), a.Y - (from.Dj * pull));
				(double X, double Y) d = to is { } other ? (b.X - (other.Di * pull), b.Y - (other.Dj * pull)) : b;
				(double X, double Y) last = a, half = a;
				double start = 0.0;

				for (int step = 1; step <= Steps; step++)
				{
					double t = step / (double)Steps;
					double u = 1.0 - t;
					(double X, double Y) next = (
						(u * u * u * a.X) + (3.0 * u * u * t * c.X) + (3.0 * u * t * t * d.X) + (t * t * t * b.X),
						(u * u * u * a.Y) + (3.0 * u * u * t * c.Y) + (3.0 * u * t * t * d.Y) + (t * t * t * b.Y));

					pieces.Add((last.X, last.Y, next.X, next.Y, start, (step * 2 > Steps && to != null) ? to.Value.Rail : from.Rail));
					start += Math.Sqrt(((next.X - last.X) * (next.X - last.X)) + ((next.Y - last.Y) * (next.Y - last.Y)));
					last = next;

					if (step * 2 == Steps)
						half = next;
				}

				return half;
			}
		}

		/// <summary>
		/// A mine: its picture (a timbered entrance in the rock), or without the artwork a plain entrance with a heap of spoil beside it
		/// </summary>
		private void DrawMine(uint[] pixels, int x, int y, int works)
		{
			if ((works & MineWork) == 0)
				return;

			if (this.objects.TryGetValue("MINE", out Texture[]? pictures))
			{
				Texture picture = pictures[(int)(Hash(x, y, 222) * pictures.Length) % pictures.Length];

				DrawShadow(pixels, Size / 2.0, Size - 13.0, picture.Width * 0.48, picture.Width * 0.14);
				Stand(pixels, picture, 1.0, Size / 2.0, Size - 6.0);
				return;
			}

			double cx = 42.0 + ((Hash(x, y, 220) - 0.5) * 4.0);
			double cy = 40.0 + ((Hash(x, y, 221) - 0.5) * 6.0);

			DrawShadow(pixels, cx - 17.0, cy + 4.0, 13.0, 5.0);

			for (int j = 0; j < Size; j++)
			{
				for (int i = 0; i < Size; i++)
				{
					double px = i + 0.5;
					double py = j + 0.5;
					int index = (j * Size) + i;

					// the spoil heap: a grey mound, lighter towards the upper left
					double hx = (px - (cx - 17.0)) / 12.0;
					double hy = (py - (cy - 1.0)) / 8.0;

					if ((hx * hx) + (hy * hy) < 1.0 && py < cy + 4.0)
						pixels[index] = Scale(0xff8d877d, 1.15 - (0.25 * (hx + hy + 1.0) / 2.0));

					// the entrance: a dark arch in a timber frame
					double ex = (px - cx) / 10.0;
					double ey = (py - cy) / 13.0;
					double arch = (ex * ex) + (Math.Min(ey, 0.0) * Math.Min(ey, 0.0));

					if (py <= cy + 2.0 && py >= cy - 13.0)
					{
						if (arch < 0.55)
							pixels[index] = 0xff1d1814;
						else if (arch < 1.0)
							pixels[index] = Scale(0xff7a5532, 0.85 + (0.3 * (1.0 - arch)));
					}
				}
			}
		}

		/// <summary>
		/// Darkens a soft ellipse of the ground (centre cx, cy in the picture)
		/// </summary>
		private static void DrawShadow(uint[] pixels, double cx, double cy, double rx, double ry)
		{
			int x0 = Math.Max(0, (int)(cx - rx - 1));
			int x1 = Math.Min(Size - 1, (int)(cx + rx + 1));
			int y0 = Math.Max(0, (int)(cy - ry - 1));
			int y1 = Math.Min(Size - 1, (int)(cy + ry + 1));

			for (int j = y0; j <= y1; j++)
			{
				for (int i = x0; i <= x1; i++)
				{
					double ex = (i + 0.5 - cx) / rx;
					double ey = (j + 0.5 - cy) / ry;
					double d = (ex * ex) + (ey * ey);

					if (d < 1.0)
					{
						int index = (j * Size) + i;
						pixels[index] = Scale(pixels[index], 0.62 + (0.38 * d));
					}
				}
			}
		}

		/// <summary>
		/// The colour at a point of the world (in high resolution pixels).
		/// </summary>
		private static double BilinearOf(double[] grid, int k, int width, int stride, int t, double fx, double fy)
		{
			double a = grid[(k * stride) + t];
			double b = grid[((k + 1) * stride) + t];
			double c = grid[((k + width) * stride) + t];
			double d = grid[((k + width + 1) * stride) + t];
			double top = a + ((b - a) * fx);

			return top + ((c + ((d - c) * fx) - top) * fy);
		}

		private static double Bilinear(double[] grid, int k, int width, double fx, double fy)
		{
			double top = grid[k] + ((grid[k + 1] - grid[k]) * fx);
			double bottom = grid[k + width] + ((grid[k + width + 1] - grid[k + width]) * fx);

			return top + ((bottom - top) * fy);
		}

		/// <summary>
		/// The colour at a point of the world (land: how much it is land, from the smooth coast; distance: from the coast;
		/// only: the land terrain when it is the same all around, otherwise -1)
		/// </summary>
		private uint Sample(double wx, double wy, int x, int y, int[] around, double land, double distance, int only,
			ReadOnlySpan<double> weights, double shade, double relief, int water)
		{
			uint color = SampleAt(wx, wy, x, y, around, land, distance, only, weights, shade, relief, water);

			// the last column of the map blends into the pictures as they begin at the first, where the world meets itself
			if (x != MapWidth - 1 || Array.IndexOf(around, River) >= 0)
				return color;

			uint first = SampleAt(wx - (MapWidth * Size), wy, x, y, around, land, distance, only, weights, shade, relief, water);

			return (color & 0xff000000) | (Mix(color, first, (wx - (x * Size)) / Size) & 0xffffff);
		}

		private uint SampleAt(double wx, double wy, int x, int y, int[] around, double land, double distance, int only,
			ReadOnlySpan<double> weights, double shade, double relief, int water)
		{
			bool isWater = land < 0.5;
			int ix = (int)Math.Floor(wx);
			int iy = (int)Math.Floor(wy);
			uint color;
			double wet = isWater ? 1.0 : 0.0;
			int flowDirection = -1;

			if (isWater)
			{
				uint deep = this.terrain[water].At(ix, iy);
				if (distance >= 40.0)
				{
					color = deep;
				}
				else
				{
					double depth = SmoothStep(4.0, 30.0, distance + ((Noise(wx / 11.0, wy / 11.0, 5) - 0.5) * 8.0));
					color = Mix(this.shallow.At(ix, iy), deep, depth);

					// where a river runs into the sea no waves break: its water runs on a little way and is lost in the sea
					double calm = 0.0;

					if (distance < 26.0 && Array.IndexOf(around, River) >= 0)
					{
						double edge = EdgeOfRiver(wx, wy, x, y, around, water, out double wide, out int direction);
						calm = 1.0 - SmoothStep(-2.0, 5.0, edge);

						if (calm > 0.0)
						{
							double fresh = (1.0 - SmoothStep(-3.0, 3.0, edge)) * (1.0 - SmoothStep(2.0, 24.0, distance));
							color = Mix(color, RiverWater(ix, iy, edge, wide, water), fresh);

							// (moving as the river does, not as the surf, see Wet; beside it the surf grows from nothing)
							if (edge < -1.0 && distance < 12.0)
							{
								flowDirection = direction;
								wet = 1.0 - SmoothStep(3.0, 12.0, distance);
							}
							else
							{
								wet = 1.0 - calm;
							}
						}
					}

					// ripples along the shore and foam where the waves meet the land
					if (distance < 22.0)
					{
						double ripple = Math.Sin((distance * 0.9) - (Noise(wx / 17.0, wy / 17.0, 6) * 6.0));

						if (ripple > 0.93)
							color = Mix(color, 0xffeaf6f6, 0.35 * (1.0 - (distance / 22.0)) * (1.0 - calm));
					}

					if (distance < 6.0)
					{
						double foam = 1.0 - SmoothStep(1.0, 3.5 + (Noise(wx / 5.0, wy / 5.0, 7) * 2.5), distance);

						if (foam > 0)
							color = Mix(color, 0xfff4fbfb, foam * 0.85 * (1.0 - calm));
					}
				}
			}
			else
			{
				if (only >= 0)
				{
					color = this.terrain[only].At(ix, iy);
				}
				else
				{
					// the textures of the terrains around, each as much as the point belongs to it
					double r = 0.0, g = 0.0, b = 0.0, total = 0.0;

					for (int t = 0; t < weights.Length; t++)
					{
						double w = weights[t];

						if (w <= 0.001)
							continue;

						uint texel = this.terrain[t].At(ix, iy);
						r += ((texel >> 16) & 0xff) * w;
						g += ((texel >> 8) & 0xff) * w;
						b += (texel & 0xff) * w;
						total += w;
					}

					color = (total <= 0.0) ? this.terrain[(int)TerrainTypeEnum.Grassland].At(ix, iy) :
						0xff000000 | ((uint)Math.Min(255.0, r / total) << 16) | ((uint)Math.Min(255.0, g / total) << 8) | (uint)Math.Min(255.0, b / total);
				}

				color = Scale(color, relief);

				// a sandy beach where the land meets the sea
				if (distance < 12.0)
				{
					double width = 5.0 + (Noise(wx / 13.0, wy / 13.0, 8) * 6.0);
					double sand = 1.0 - SmoothStep(width - 2.0, width + 1.0, distance);

					if (sand > 0)
						color = Mix(color, this.beach.At(ix, iy), sand);
				}

				if (Array.IndexOf(around, River) >= 0)
					color = DrawRiver(color, wx, wy, x, y, around, ix, iy, water, out wet, out flowDirection);
			}

			return Wet(Scale(color, shade), wet, flowDirection);
		}

		/// <summary>
		/// Marks how much a pixel is water (0 - 1) in its alpha byte, 255 less the mark: 0 for none; 1 - 127 for the sea, as
		/// much as it is water; 128 - 255 for a river, which way it flows (StepX/StepY, 32 apiece) and as much as it is water
		/// (0 - 31). The screen keeps the mark apart from the pixel (see GBitmap.SetHiResRegion); the browser's page moves
		/// the water by it. Anything drawn over the pixel (an object, a shadow, the fade at the explored edge) mixes it
		/// opaque again, so it stays still; the sea keeps a mark of 1 there, so that it is not taken for a shore.
		/// </summary>
		private static uint Wet(uint color, double wet, int flowDirection = -1)
		{
			wet = Math.Clamp(wet, 0.0, 1.0);
			int mark = (flowDirection < 0) ? (int)Math.Round(wet * 127.0) : (int)Math.Round(wet * 31.0);

			if (mark > 0 && flowDirection >= 0)
				mark += 128 + (flowDirection * 32);

			return (color & 0xffffff) | ((uint)(255 - mark) << 24);
		}

		/// <summary>
		/// How much a pixel is water (0 - 1), by its mark (see Wet)
		/// </summary>
		private static double WetOf(uint color)
		{
			int mark = 255 - (int)(color >> 24);

			return (mark < 128) ? mark / 127.0 : (mark & 31) / 31.0;
		}

		/// <summary>
		/// How much a point is land (0 - 1), from the land squares around it weighed by how near their middles are,
		/// so the coast is a smooth curve; the coast is where it is one half. distance: about how far the point is from the coast.
		/// </summary>
		private static double Landness(double wx, double wy, int x, int y, int[] wide, int water, out double distance)
		{
			return Landness(wx, wy, x, y, wide, 5, water, out distance);
		}

		/// <summary>
		/// Landness from the n x n squares around square x, y (n is 5, or 3 for a quick estimate)
		/// </summary>
		private static double Landness(double wx, double wy, int x, int y, int[] wide, int n, int water, out double distance)
		{
			// a slow gentle wobble, so the curves are not perfectly round
			double px = wx + ((Noise(wx / 57.0, wy / 57.0, 21) - 0.5) * 18.0);
			double py = wy + ((Noise(wx / 57.0, wy / 57.0, 22) - 0.5) * 18.0);
			const double Spread = Size * 0.6;
			double s2 = Spread * Spread;
			double sum = 0.0, landSum = 0.0, dSumX = 0.0, dSumY = 0.0, dLandX = 0.0, dLandY = 0.0;

			int half = n / 2;

			for (int k = 0; k < n * n; k++)
			{
				double cx = ((x + (k % n) - half) * Size) + (Size / 2.0);
				double cy = ((y + (k / n) - half) * Size) + (Size / 2.0);
				double ex = px - cx;
				double ey = py - cy;
				double w = Math.Exp(-((ex * ex) + (ey * ey)) / s2);
				double gx = -2.0 * ex / s2 * w;
				double gy = -2.0 * ey / s2 * w;
				sum += w;
				dSumX += gx;
				dSumY += gy;

				if (wide[k] != water)
				{
					landSum += w;
					dLandX += gx;
					dLandY += gy;
				}
			}

			double land = landSum / sum;
			double gradX = ((dLandX * sum) - (landSum * dSumX)) / (sum * sum);
			double gradY = ((dLandY * sum) - (landSum * dSumY)) / (sum * sum);
			double gradient = Math.Sqrt((gradX * gradX) + (gradY * gradY));
			distance = (gradient > 1e-9) ? Math.Min(1000.0, Math.Abs(land - 0.5) / gradient) : 1000.0;

			return land;
		}

		/// <summary>
		/// How much a (moved) point belongs to each land terrain around it (weights, adding up to 1): each land square counts
		/// by how near the point is to it, so one terrain fades into the next along a wandering border. Returns how hilly it is.
		/// </summary>
		private static double LandWeights(int[] around, int x, int y, double jx, double jy, int water, Span<double> weights)
		{
			const double Softness = 7.0;
			weights.Clear();
			double total = 0.0;

			for (int j = -1; j <= 1; j++)
			{
				for (int i = -1; i <= 1; i++)
				{
					int type = LandOf(around[((j + 1) * 3) + i + 1]);

					if (type == water)
						continue;

					// distance from the point to the square (0 inside it)
					double left = (x + i) * Size;
					double top = (y + j) * Size;
					double ex = Math.Max(0.0, Math.Max(left - jx, jx - (left + Size)));
					double ey = Math.Max(0.0, Math.Max(top - jy, jy - (top + Size)));
					double d = Math.Sqrt((ex * ex) + (ey * ey)) / Softness;
					double weight = Math.Exp(-d * d);
					weights[type] += weight;
					total += weight;
				}
			}

			if (total <= 0.0)
			{
				weights[(int)TerrainTypeEnum.Grassland] = 1.0;
				return 0.0;
			}

			for (int t = 0; t < weights.Length; t++)
			{
				weights[t] /= total;
			}

			// how hilly the point is: hills roll gently, mountains more
			return weights[(int)TerrainTypeEnum.Hills] + (weights[(int)TerrainTypeEnum.Mountains] * 1.6);
		}

		/// <summary>
		/// The light on rolling ground: a bumpy height made of smooth noise, brighter where it faces the upper left
		/// and darker on the far slopes (strength: how hilly the ground is)
		/// </summary>
		// how high each terrain stands, for the lie of the land (the sea lies below the land, hills and mountains above it)
		private static readonly double[] Heights = [0.0, 0.0, 0.0, 0.15, 1.0, 2.2, 0.0, 0.1, -0.1, 0.1, -0.5, 0.0];

		/// <summary>
		/// The light on the lie of the land at a point (1 for flat ground): a smooth height over the squares around (each
		/// terrain's height, spread over about a square and a half, roughened where it is high), lit from the upper left,
		/// so a range of hills or mountains stands out as one and the land slopes down to the sea. It runs on across
		/// squares, as it depends on the point and the terrains only.
		/// </summary>
		private static double Lie(double wx, double wy, int x, int y, int[] wide)
		{
			double Height(double px, double py)
			{
				double sum = 0.0, total = 0.0;

				for (int k = 0; k < 25; k++)
				{
					double cx = ((x + (k % 5) - 2) * Size) + (Size / 2.0);
					double cy = ((y + (k / 5) - 2) * Size) + (Size / 2.0);
					double d2 = (((px - cx) * (px - cx)) + ((py - cy) * (py - cy))) / (Size * Size * 0.55);
					double w = Math.Exp(-d2);
					sum += Heights[wide[k]] * w;
					total += w;
				}

				double height = sum / total;

				return height * (1.0 + ((Noise(px / 23.0, py / 23.0, 33) - 0.5) * 0.9) + ((Noise(px / 9.0, py / 9.0, 34) - 0.5) * 0.35));
			}

			const double Step = 3.0;
			double slopeX = (Height(wx + Step, wy) - Height(wx - Step, wy)) / (2.0 * Step);
			double slopeY = (Height(wx, wy + Step) - Height(wx, wy - Step)) / (2.0 * Step);

			// ground that rises towards the lower right faces the light
			return Math.Clamp(1.0 + ((slopeX + slopeY) * 9.0), 0.62, 1.3);
		}

		/// <summary>
		/// Softer colours: every pixel a little nearer its own grey, as seen through a little air (the water mark in the
		/// alpha byte is kept)
		/// </summary>
		private static void Soften(uint[] pixels)
		{
			const double Keep = 0.84;

			for (int i = 0; i < pixels.Length; i++)
			{
				uint c = pixels[i];
				double r = (c >> 16) & 0xff, g = (c >> 8) & 0xff, b = c & 0xff;
				double grey = (r * 0.3) + (g * 0.59) + (b * 0.11);
				uint nr = (uint)Math.Clamp((grey + ((r - grey) * Keep)) * 0.98 + 3.0, 0.0, 255.0);
				uint ng = (uint)Math.Clamp((grey + ((g - grey) * Keep)) * 0.98 + 3.0, 0.0, 255.0);
				uint nb = (uint)Math.Clamp((grey + ((b - grey) * Keep)) * 0.98 + 5.0, 0.0, 255.0);
				pixels[i] = (c & 0xff000000) | (nr << 16) | (ng << 8) | nb;
			}
		}

		private static double Relief(double wx, double wy, double strength)
		{
			static double Height(double x, double y) => Noise(x / 26.0, y / 26.0, 31) + (Noise(x / 11.0, y / 11.0, 32) * 0.35);

			const double Step = 1.5;
			double slopeX = (Height(wx + Step, wy) - Height(wx - Step, wy)) / (2.0 * Step);
			double slopeY = (Height(wx, wy + Step) - Height(wx, wy - Step)) / (2.0 * Step);

			// the ground rises towards the lower right where it faces the light (upper left)
			double light = (slopeX + slopeY) * 26.0;

			return Math.Clamp(1.0 + (light * 0.3 * Math.Min(1.0, strength)), 0.82, 1.18);
		}

		/// <summary>
		/// Rivers: a winding channel from the middle of each river square to its river and sea neighbours
		/// (the four sides, as in the game), with darker banks. It runs on across squares, like the coast.
		/// </summary>
		private uint DrawRiver(uint color, double wx, double wy, int x, int y, int[] around, int ix, int iy, int water, out double wet,
			out int flowDirection)
		{
			wet = 0.0;
			flowDirection = -1;

			double edge = EdgeOfRiver(wx, wy, x, y, around, water, out double width, out flowDirection);
			const double Green = 15.0;

			if (edge > Green)
			{
				flowDirection = -1;
				return color;
			}

			// the land beside the river is greener, less and less away from it
			double lush = 1.0 - SmoothStep(1.0, Green, edge + ((Noise(wx / 9.0, wy / 9.0, 18) - 0.5) * 8.0));
			color = Mix(color, Mix(Scale(this.terrain[(int)TerrainTypeEnum.Grassland].At(ix, iy), 0.92), 0xff55803a, 0.3), lush * 0.6);

			// the bank: a little damp earth
			double bank = 1.0 - SmoothStep(0.3, 3.0, edge);
			color = Mix(color, Scale(Mix(color, 0xff5c5236, 0.5), 0.85), bank * 0.6);

			// stones along it, at most one in every 9 x 9 pixels, lit from the upper left
			if (edge > 0.0 && edge < 7.0)
			{
				int cellX = ix / 9;
				int cellY = iy / 9;

				if (Hash(cellX, cellY, 210) < 0.16)
				{
					double ox = wx - ((cellX * 9) + 2.5 + (Hash(cellX, cellY, 211) * 4.0));
					double oy = wy - ((cellY * 9) + 2.5 + (Hash(cellX, cellY, 212) * 4.0));
					double from = Math.Sqrt((ox * ox) + (oy * oy * 1.7));

					if (from < 2.2)
						color = Mix(color, (ox + oy < -0.4) ? 0xffa9a496 : 0xff6d6960, Math.Min(1.0, (2.2 - from) * 1.5));
				}
			}

			// the water: the shallow sea's texture, clear and light at the edge, deep and dark in the middle
			double inWater = 1.0 - SmoothStep(-1.1, 0.4, edge);
			uint river = RiverWater(ix, iy, edge, width, water);

			wet = inWater;

			if (inWater <= 0.0)
				flowDirection = -1;

			color = Mix(color, river, inWater);

			// an ink line along both banks, like the outlines of everything else that is drawn on the land
			double line = SmoothStep(-1.0, -0.2, edge) * (1.0 - SmoothStep(0.3, 1.2, edge));
			color = Mix(color, 0xff343c36, line * 0.8);

			// tufts of reeds that stand at the water's edge: some of the places in a grid of 20 x 20 pixels that are there
			int tuftX = ix / 20;
			int tuftY = iy / 20;

			if (edge > -4.0 && Hash(tuftX, tuftY, 220) < 0.5)
			{
				double footX = (tuftX * 20) + 6.0 + (Hash(tuftX, tuftY, 221) * 8.0);
				double footY = (tuftY * 20) + 11.0 + (Hash(tuftX, tuftY, 222) * 7.0);
				double up = footY - wy;

				if (up > -1.0 && up < 10.0 && Math.Abs(wx - footX) < 6.0)
				{
					double foot = EdgeOfRiver(footX, footY, x, y, around, water, out _, out _);

					if (foot > -1.0 && foot < 3.5)
					{
						double cover = 0.0;

						for (int blade = 0; blade < 5; blade++)
						{
							double tall = 6.0 + (Hash(tuftX + blade, tuftY, 223) * 3.5);
							double lean = ((blade - 2) * 0.22) + ((Hash(tuftX, tuftY + blade, 224) - 0.5) * 0.15);
							double off = Math.Abs(wx - footX - ((blade - 2) * 0.7) - (lean * up * up / 9.0));

							if (up < tall)
								cover = Math.Max(cover, 1.0 - SmoothStep(0.25, 0.95 - (0.35 * up / tall), off));
						}

						if (cover > 0.0)
						{
							color = Mix(color, Mix(0xff33502a, 0xff9aa65a, up / 9.0), cover * 0.9);
							wet = Math.Min(wet, 1.0 - cover);
						}
					}
				}
			}

			return color;
		}

		/// <summary>
		/// How far a point is from the edge of the river in the squares around square x, y: less than 0 in the water; and half the
		/// river's width there, and which way it flows
		/// </summary>
		private double EdgeOfRiver(double wx, double wy, int x, int y, int[] around, int water, out double width, out int flowDirection)
		{
			flowDirection = -1;

			// the channel meanders: the point is moved by noise, in wide bends and small ones, before its distance to the
			// river's course is measured
			double px = wx + ((Noise(wx / 52.0, wy / 52.0, 11) - 0.5) * 30.0) + ((Noise(wx / 21.0, wy / 21.0, 15) - 0.5) * 6.0);
			double py = wy + ((Noise(wx / 52.0, wy / 52.0, 12) - 0.5) * 30.0) + ((Noise(wx / 21.0, wy / 21.0, 16) - 0.5) * 6.0);
			double edge = 1000.0;       // how far the point is from the water's edge: less than 0 in the river
			width = 1.0;

			for (int j = -1; j <= 1; j++)
			{
				for (int i = -1; i <= 1; i++)
				{
					if (around[((j + 1) * 3) + i + 1] != River)
						continue;

					int sx = x + i;
					int sy = Math.Clamp(y + j, 0, 49);
					int direction = this.flow![(sy * 80) + (((sx % 80) + 80) % 80)];
					double cx = (sx * Size) + (Size / 2.0);
					double cy = (sy * Size) + (Size / 2.0);

					// the course stays within its square (and a little way out into the sea): too far to matter?
					if (Math.Abs(px - cx) > Size + 26.0 || Math.Abs(py - cy) > Size + 26.0)
						continue;

					double d = EdgeOfCourse(px, py, sx, sy, cx, cy, direction,
						direction >= 0 && IsSeaAt(around, i + StepX[direction], j + StepY[direction], water), out double wide);

					if (d < edge)
					{
						edge = d;
						width = wide;
						flowDirection = direction;
					}
				}
			}

			// the water's edge is uneven
			return edge + ((Noise(wx / 6.0, wy / 6.0, 17) - 0.5) * Math.Min(2.4, width * 0.6));
		}

		/// <summary>
		/// The colour of a river's water this far from its edge (less than 0 in the water), light there and dark in the middle
		/// </summary>
		private uint RiverWater(int ix, int iy, double edge, double width, int water)
		{
			double deep = SmoothStep(0.0, Math.Max(3.0, width), -edge);
			uint river = Mix(Scale(this.shallow.At(ix, iy), 1.02), this.terrain[water].At(ix, iy), 0.25 + (deep * 0.45));

			return Mix(Mix(river, 0xff86b9ae, (1.0 - deep) * 0.28), 0xff1d4f6e, deep * 0.3);
		}

		/// <summary>
		/// Half the width of a river where this many river squares have drained into it
		/// </summary>
		private static double RiverWidth(int drained) => Math.Min(9.5, 2.0 + (1.5 * Math.Sqrt(drained)));

		/// <summary>
		/// How far a point is from the water's edge of a river's course through its square SX, SY (middle CX, CY), less than 0 in
		/// the water; and half the river's width there. The course runs from the middle of each side where a river runs in, curving
		/// round the middle, to the middle of the side it runs out of (a quadratic curve: a turn becomes a bend as wide as the
		/// square allows, and the courses of neighbouring squares meet heading the same way), and widens on the way from what
		/// runs in to what runs out. A source starts thin, at the middle; a river into the sea opens towards it and goes on a
		/// little way into it.
		/// </summary>
		private double EdgeOfCourse(double px, double py, int sx, int sy, double cx, double cy, int direction, bool intoSea, out double width)
		{
			double half = Size / 2.0;
			double ox = cx, oy = cy;
			double best = double.MaxValue;
			double bestWidth = 1.0;
			bool any = false;
			double end = RiverWidth(this.drained![(sy * 80) + (((sx % 80) + 80) % 80)]);

			void Take(double distance, double wide)
			{
				if (distance - wide < best)
				{
					best = distance - wide;
					bestWidth = wide;
				}
			}

			if (direction >= 0)
			{
				ox += StepX[direction] * half;
				oy += StepY[direction] * half;

				if (intoSea)
				{
					double mouth = DistanceToSegment(px, py, ox, oy, cx + (StepX[direction] * Size * 0.8), cy + (StepY[direction] * Size * 0.8), out double t);
					end *= 1.35;
					Take(mouth, end * (1.0 + (t * 0.9)));
				}
			}

			for (int d = 0; d < 4; d++)
			{
				int ny = sy + StepY[d];

				if (ny < 0 || ny >= 50)
					continue;

				int from = (ny * 80) + ((((sx + StepX[d]) % 80) + 80) % 80);

				// a neighbour running into this square
				if (this.flow![from] != (d ^ 1))
					continue;

				any = true;
				double start = RiverWidth(this.drained![from]);
				double ix = cx + (StepX[d] * half);
				double iy = cy + (StepY[d] * half);
				double distance = (direction >= 0) ? DistanceToCurve(px, py, ix, iy, cx, cy, ox, oy, out double t) : DistanceToSegment(px, py, ix, iy, cx, cy, out t);
				Take(distance, start + ((end - start) * t * t));
			}

			int mouthAt = this.secondMouth![(sy * 80) + (((sx % 80) + 80) % 80)];

			if (mouthAt >= 0)
			{
				double seaX = cx + (StepX[mouthAt] * Size * 0.8);
				double seaY = cy + (StepY[mouthAt] * Size * 0.8);
				double distance = DistanceToCurve(px, py, seaX, seaY, cx, cy, ox, oy, out double t);
				Take(distance, end * (1.6 - (t * 0.6)));
			}
			else if (!any)
			{
				double distance = DistanceToSegment(px, py, cx - ((ox - cx) * 0.3), cy - ((oy - cy) * 0.3), ox, oy, out double t);
				Take(distance, 0.7 + ((end - 0.7) * t));
			}

			width = bestWidth;

			return best;
		}

		/// <summary>
		/// How far a point is from the quadratic curve from A to C pulled towards B (measured along 12 straight pieces),
		/// and how far along it (0 - 1) the nearest point is
		/// </summary>
		private static double DistanceToCurve(double px, double py, double ax, double ay, double bx, double by, double cx, double cy, out double along)
		{
			const int Pieces = 12;
			double best = double.MaxValue;
			double lx = ax, ly = ay;
			along = 0.0;

			for (int k = 1; k <= Pieces; k++)
			{
				double t = k / (double)Pieces;
				double u = 1.0 - t;
				double x = (u * u * ax) + (2.0 * u * t * bx) + (t * t * cx);
				double y = (u * u * ay) + (2.0 * u * t * by) + (t * t * cy);
				double distance = DistanceToSegment(px, py, lx, ly, x, y, out double on);

				if (distance < best)
				{
					best = distance;
					along = (k - 1 + on) / Pieces;
				}

				lx = x;
				ly = y;
			}

			return best;
		}

		private static bool IsSeaAt(int[] around, int i, int j, int water)
		{
			return i >= -1 && i <= 1 && j >= -1 && j <= 1 && around[((j + 1) * 3) + i + 1] == water;
		}

		private static double DistanceToSegment(double px, double py, double ax, double ay, double bx, double by, out double t)
		{
			double dx = bx - ax;
			double dy = by - ay;
			double length = (dx * dx) + (dy * dy);
			t = (length <= 0.0) ? 0.0 : Math.Clamp((((px - ax) * dx) + ((py - ay) * dy)) / length, 0.0, 1.0);
			double qx = ax + (t * dx) - px;
			double qy = ay + (t * dy) - py;

			return Math.Sqrt((qx * qx) + (qy * qy));
		}

		private static double SmoothStep(double from, double to, double value)
		{
			double t = Math.Clamp((value - from) / (to - from), 0.0, 1.0);

			return t * t * (3.0 - (2.0 * t));
		}

		private static uint Mix(uint a, uint b, double t)
		{
			t = Math.Clamp(t, 0.0, 1.0);
			uint r = (uint)((((a >> 16) & 0xff) * (1.0 - t)) + (((b >> 16) & 0xff) * t));
			uint g = (uint)((((a >> 8) & 0xff) * (1.0 - t)) + (((b >> 8) & 0xff) * t));
			uint bl = (uint)(((a & 0xff) * (1.0 - t)) + ((b & 0xff) * t));

			return 0xff000000 | (r << 16) | (g << 8) | bl;
		}

		private static uint Scale(uint color, double factor)
		{
			uint r = (uint)Math.Min(255.0, ((color >> 16) & 0xff) * factor);
			uint g = (uint)Math.Min(255.0, ((color >> 8) & 0xff) * factor);
			uint b = (uint)Math.Min(255.0, (color & 0xff) * factor);

			return 0xff000000 | (r << 16) | (g << 8) | b;
		}

		/// <summary>
		/// Smooth value noise between 0 and 1, the same on every machine (no random numbers are used).
		/// </summary>
		private static double Noise(double x, double y, int seed)
		{
			int x0 = (int)Math.Floor(x);
			int y0 = (int)Math.Floor(y);
			double fx = x - x0;
			double fy = y - y0;
			fx = fx * fx * (3.0 - (2.0 * fx));
			fy = fy * fy * (3.0 - (2.0 * fy));
			double a = Hash(x0, y0, seed);
			double b = Hash(x0 + 1, y0, seed);
			double c = Hash(x0, y0 + 1, seed);
			double d = Hash(x0 + 1, y0 + 1, seed);

			return ((a + ((b - a) * fx)) * (1.0 - fy)) + ((c + ((d - c) * fx)) * fy);
		}

		private static double Hash(int x, int y, int seed)
		{
			unchecked
			{
				uint h = (uint)((x * 374761393) + (y * 668265263) + (seed * 1442695041));
				h = (h ^ (h >> 13)) * 1274126177;
				h ^= h >> 16;

				return (h & 0xffffff) / (double)0xffffff;
			}
		}
	}
}
