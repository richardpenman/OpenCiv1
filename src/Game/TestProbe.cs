using OpenCiv1.Graphics;
using System.Linq;

namespace OpenCiv1
{
	/// <summary>
	/// What the game is waiting for, for automated tests (the test suites in tests/ read it):
	/// the text of the open menu box, the title of the open text box, and whether a note waits for a key. Written by the game thread, read by others.
	/// </summary>
	public static class TestProbe
	{
		private static volatile string _menu = "";
		private static volatile string _textBox = "";
		private static volatile bool _waitingForKey = false;

		/// <summary>The text of the menu box the game waits on (lines separated by '\n'), or empty.</summary>
		public static string Menu
		{
			get => _menu;
			set => _menu = value;
		}

		private static volatile bool _waitingForOrders = false;

		/// <summary>
		/// For tests: the disaster (0 - 9, as GameEngine.F20_0000_0540_GenerateCityDisaster numbers them) that strikes the
		/// human's first city when the turn ends, or -1
		/// </summary>
		public static volatile int ForcedDisaster = -1;

		/// <summary>
		/// For tests: the city (1 - 127) the end of turn's disaster draw picks, and the disaster (0 - 9) it draws, as a copy
		/// of CIV.EXE patched to draw them does (the original comparison); -1 for none
		/// </summary>
		public static volatile int ForcedDisasterCity = -1;

		public static volatile int ForcedDisasterKind = -1;

		/// <summary>
		/// For tests: how the next battle's draws come out, 1 the attacker wins, 0 the defender (and the winner does not
		/// become a veteran), as a copy of CIV.EXE patched to draw them does (the original comparison); -1 for the random draws
		/// </summary>
		public static volatile int ForcedBattle = -1;

		/// <summary>
		/// For tests: whether the screens an animation shows are recorded (see RecordFrame), and those recorded: each
		/// screen the game shows while it waits between an animation's frames, when it differs from the one before
		/// </summary>
		public static volatile bool Recording = false;

		private static readonly List<byte[]> recordedFrames = new();

		// whether the cycling colours are recorded as they are at each frame (against the original, whose water cycles too)
		private static volatile bool recordLiveColors = false;

		private const int MaximumRecordedFrames = 1000;

		// a recording asked for, which starts when the game takes the next key (in the browser a key takes longer to
		// arrive: the frames before it would differ)
		private static volatile bool recordingArmed = false;

		/// <summary>Starts a recording a test asked for, when the game takes a key.</summary>
		public static void KeyTaken(OpenCiv1Game game)
		{
			if (!recordingArmed)
				return;

			recordingArmed = false;

			lock (recordedFrames)
			{
				recordedFrames.Clear();
			}

			Recording = true;
			RecordFrame(game);
		}

		private static long _lastAnimationFrame = 0;

		/// <summary>Whether the map is being redrawn behind a fade to black, until its colours come back.</summary>
		public static volatile bool Blanking = false;

		/// <summary>How long ago an animation that a key cuts short (the invaders', the city's disorder and celebration)
		/// drew its last frame: one still for a while (the invaders gone off the screen) has not ended yet.</summary>
		public static long AnimationMilliseconds => Environment.TickCount64 - Interlocked.Read(ref _lastAnimationFrame);

		/// <summary>A frame of an animation that a key cuts short: noted for the tests, and recorded as any other.</summary>
		public static void AnimationFrame(OpenCiv1Game game)
		{
			Interlocked.Exchange(ref _lastAnimationFrame, Environment.TickCount64);
			RecordFrame(game);
		}

		/// <summary>Records the screen the game shows, if a test asked for it (called each time the game waits on a timer).</summary>
		public static void RecordFrame(OpenCiv1Game game)
		{
			if (!Recording)
				return;

			byte[]? rgb = null;

			if (game.Graphics.Screens.ContainsKey(0))
			{
				lock (OpenCiv1Game.GraphicsLock)
				{
					GBitmap screen = game.Graphics.Screens.GetValueByKey(0);
					Avalonia.Media.Color[] colors = new Avalonia.Media.Color[256];

					// (a cycling colour as it is before its cycle moves on, so that the frames do not depend on how fast the
					// game runs, nor on when the recording started)
					for (int i = 0; i < 256; i++)
					{
						colors[i] = (!recordLiveColors && game.CommonTools.TryGetPaletteCycleStartColor(i, out Avalonia.Media.Color startColor)) ?
							startColor : screen.Palette[(byte)i];
					}
					rgb = new byte[screen.Width * screen.Height * 3];

					for (int i = 0; i < screen.Width * screen.Height; i++)
					{
						Avalonia.Media.Color color = colors[screen.Pixels[i]];
						rgb[i * 3] = color.R;
						rgb[(i * 3) + 1] = color.G;
						rgb[(i * 3) + 2] = color.B;
					}
				}
			}

			lock (recordedFrames)
			{
				if (rgb != null && recordedFrames.Count < MaximumRecordedFrames &&
					(recordedFrames.Count == 0 || !rgb.AsSpan().SequenceEqual(recordedFrames[^1])))
				{
					recordedFrames.Add(rgb);
				}
			}
		}

		/// <summary>
		/// For tests: the player whose first city goes over to the barbarians when the turn ends ("declare independence",
		/// as when a city in disorder admires a barbarian city), or -1
		/// </summary>
		public static volatile int ForcedIndependence = -1;

		/// <summary>
		/// For tests: the human loses at the start of the next turn, as with no city and no settlers left
		/// </summary>
		public static volatile bool ForcedDefeat = false;
		private static volatile string _activeUnit = "";

		/// <summary>The number of the unit that waits for orders, 128 at the end of the turn</summary>
		public static volatile int ActiveUnitID = 128;

		/// <summary>
		/// The type of the unit that waits for orders, or empty at the end of the turn
		/// </summary>
		public static string ActiveUnit
		{
			get => _activeUnit;
			set => _activeUnit = value;
		}

		/// <summary>
		/// The map waits for the player's orders: a unit blinks, or "End of Turn" does
		/// </summary>
		public static bool WaitingForOrders
		{
			get => _waitingForOrders;
			set => _waitingForOrders = value;
		}

		/// <summary>True while a note or message waits for any key (or a click) to go on.</summary>
		public static bool WaitingForKey
		{
			get => _waitingForKey;
			set => _waitingForKey = value;
		}

		private static volatile string _page = "";

		/// <summary>For tours: the page a test hook shows (such as "UnitType 3"), or empty.</summary>
		public static string Page
		{
			get => _page;
			set => _page = value;
		}

		/// <summary>The title of the text box the game waits on, or empty.</summary>
		public static string TextBox
		{
			get => _textBox;
			set => _textBox = value;
		}

		private static long _lastIdlePoll;

		/// <summary>
		/// Called when the game looks for a key and finds none: it is waiting for the player (or showing an animation it lets
		/// the player skip). The suites use it to know when a screen is ready, also on screens that never stop moving.
		/// </summary>
		public static void WaitingForInput()
		{
			Interlocked.Exchange(ref _lastIdlePoll, Environment.TickCount64);
		}

		/// <summary>Milliseconds since the game last looked for a key and found none.</summary>
		public static long IdleMilliseconds => Environment.TickCount64 - Interlocked.Read(ref _lastIdlePoll);

		private static readonly List<string> _layoutProblems = new();
		private static readonly List<string> _missingPictures = new();

		/// <summary>
		/// Text drawn since the last report, judged when the report is taken: the palette can be fading in or out while text
		/// is drawn, so colours are compared in the palette the screen has when the picture is taken.
		/// </summary>
		private static readonly Dictionary<string, (GBitmap Screen, byte Front, int[] Around, int[] Letters)> _drawnText = new();

		// text that looked hard to read at the last report: reported if it still does at the next (a picture can catch
		// the screen a moment before its colours are set)
		private static readonly HashSet<string> _suspectText = new();
		private static readonly Dictionary<string, HashSet<byte>> _textColours = new();

		/// <summary>Turns on the layout checks (for tests: the game then reports text it draws badly, see LayoutProblem).</summary>
		public static bool CheckLayout { get; set; }

		/// <summary>Reports a layout problem, such as text cut off, off the screen or hard to read (only with CheckLayout).</summary>
		public static void LayoutProblem(string text)
		{
			if (!CheckLayout)
				return;

			lock (_layoutProblems)
			{
				if (_layoutProblems.Count < 100 && !_layoutProblems.Contains(text))
				{
					_layoutProblems.Add(text);
				}
			}
		}

		// the pictures the game has loaded: each screen of the game is drawn from one, so a test suite can tell which
		// screens its tests reached (a handful of names, so always kept)
		private static readonly SortedSet<string> _shownPictures = new(StringComparer.Ordinal);

		/// <summary>Notes a picture the game loads, for a test suite's count of the screens it reached.</summary>
		public static void PictureShown(string name)
		{
			lock (_shownPictures)
			{
				_shownPictures.Add(name.ToUpperInvariant());
			}
		}

		/// <summary>Notes a picture that is missing (neither the original file nor replacement artwork), shown as a blank area.</summary>
		public static void MissingPicture(string name)
		{
			if (!CheckLayout)
				return;

			lock (_layoutProblems)
			{
				if (!_missingPictures.Contains(name))
				{
					_missingPictures.Add(name);
				}
			}
		}

		/// <summary>The layout problems and missing pictures reported since the last call, as JSON; clears them.</summary>
		public static string TakeLayoutReport()
		{
			static string Text(string value) => "\"" + System.Text.Encodings.Web.JavaScriptEncoder.Default.Encode(value) + "\"";

			lock (_layoutProblems)
			{
				// (while the palette fades, the text drawn is kept to be judged at a later picture)
				bool fading = PaletteFading();
				HashSet<string> suspects = new();

				foreach (KeyValuePair<string, (GBitmap Screen, byte Front, int[] Around, int[] Letters)> drawn in fading ? [] : _drawnText)
				{
					// text that blinks (as "End of Turn" does) is drawn in turn in its colour and in the colour around it:
					// its hidden half is not a problem when the same text is also drawn there in another colour
					string place = drawn.Key[..drawn.Key.LastIndexOf(", colour ", StringComparison.Ordinal)];

					if (_textColours.TryGetValue(place, out HashSet<byte>? colours) && colours.Count > 1)
						continue;

					// text since covered (by a picture over the screen, such as a leader's) is judged no more: the colours
					// are those of the screen as it is now
					int shownLetters = drawn.Value.Letters.Count(i => drawn.Value.Screen.Pixels[i] == drawn.Value.Front);

					if (shownLetters * 2 < drawn.Value.Letters.Length)
						continue;

					string? problem = JudgeText(drawn.Key, drawn.Value.Screen, drawn.Value.Front, drawn.Value.Around);

					if (problem != null)
					{
						if (_suspectText.Contains(drawn.Key))
						{
							LayoutProblem(problem);
						}
						else
						{
							suspects.Add(drawn.Key);
						}
					}
				}

				if (!fading)
				{
					// the text that looked hard to read is judged again at the next report; the rest is done
					foreach (string key in _drawnText.Keys.Where(key => !suspects.Contains(key)).ToList())
					{
						_drawnText.Remove(key);
					}

					_suspectText.Clear();
					_suspectText.UnionWith(suspects);
				}

				string json = $"{{\"problems\":[{string.Join(",", _layoutProblems.Select(Text))}],\"missing\":[{string.Join(",", _missingPictures.Select(Text))}]}}";
				_layoutProblems.Clear();
				_missingPictures.Clear();

				return json;
			}
		}

		/// <summary>
		/// Checks text the game has just drawn on the visible screen (with CheckLayout): it must fit on the screen, and stand out
		/// from the pixels right next to its letters (a shadow or outline counts). Called by the graphics driver after DrawString.
		/// </summary>
		internal static void CheckDrawnText(GBitmap screen, GFont font, string text, GRectangle area, int width, int height, byte frontColor, PixelWriteModeEnum writeMode)
		{
			if (string.IsNullOrWhiteSpace(text) || width <= 0 || height <= 0)
				return;

			string shown = text.Length > 40 ? text[..40] + "..." : text;
			int left = area.X, top = area.Y;

			if (left < 0 || top < 0 || left + width > screen.Width || top + height > screen.Height)
			{
				LayoutProblem($"text off the screen: '{shown}' at {left},{top}, {width} x {height}");
			}

			// the letters' own pixels: the same text drawn on a blank bitmap
			GBitmap shape = new GBitmap(width, height);
			shape.DrawString(text, font, new GRectangle(0, 0, width, height), 1, 0, writeMode);
			byte[] letters = shape.Pixels;
			byte[] pixels = screen.Pixels;
			int[] around = new int[256];
			List<int> letterPixels = new();

			for (int y = 0; y < height; y++)
			{
				for (int x = 0; x < width; x++)
				{
					int sx = left + x, sy = top + y;

					if (sx < 0 || sy < 0 || sx >= screen.Width || sy >= screen.Height)
						continue;

					if (letters[(y * width) + x] != 0)
					{
						letterPixels.Add((sy * screen.Width) + sx);
						continue;
					}

					bool nextToLetter = false;

					for (int dy = -1; dy <= 1 && !nextToLetter; dy++)
					{
						for (int dx = -1; dx <= 1; dx++)
						{
							int nx = x + dx, ny = y + dy;

							if (nx >= 0 && nx < width && ny >= 0 && ny < height && letters[(ny * width) + nx] != 0)
							{
								nextToLetter = true;
								break;
							}
						}
					}

					if (nextToLetter)
					{
						around[pixels[(sy * screen.Width) + sx]]++;
					}
				}
			}

			lock (_layoutProblems)
			{
				string place = $"'{shown}' at {left},{top}";
				int most = Array.IndexOf(around, around.Max());

				if (most == frontColor && _drawnText.Keys.Any(key => key.StartsWith(place + ",", StringComparison.Ordinal)))
				{
					// the same text drawn again in the colour around it: the game erases it (as the original does with
					// "Allows:" when a technology allows nothing)
					foreach (string key in _drawnText.Keys.Where(key => key.StartsWith(place + ",", StringComparison.Ordinal)).ToList())
					{
						_drawnText.Remove(key);
					}
				}
				else if (_drawnText.Count < 5000)
				{
					_drawnText[$"{place}, colour {frontColor}"] = (screen, frontColor, around, letterPixels.ToArray());
				}

				// every colour a text has been drawn in at its place, for the whole game (blinking text is drawn in two)
				if (_textColours.Count < 20000)
				{
					if (!_textColours.TryGetValue(place, out HashSet<byte>? colours))
						_textColours[place] = colours = new HashSet<byte>();

					colours.Add(frontColor);
				}
			}
		}

		/// <summary>
		/// True while the palette fades (from one set of colours to another): text is judged once it has settled
		/// </summary>
		public static Func<bool> PaletteFading { get; set; } = () => false;

		/// <summary>
		/// True while the colours on the screen stand in for a palette file that is missing (the replacement art not made
		/// yet): text is not judged against them.
		/// </summary>
		public static bool StandInColours { get; set; }

		/// <summary>Text is hard to read when most pixels right next to its letters are close to its own colour: returns why, or null.</summary>
		private static string? JudgeText(string what, GBitmap screen, byte frontColor, int[] around)
		{
			// not while the colours stand in for a missing palette; while the screen fades in or out (every colour dimmed by
			// the same factor), the colours are compared as they will be once it is lit: relative to the brightest
			int brightest = Enumerable.Range(0, 256).Max(i => Math.Max(screen.Palette[(byte)i].R, Math.Max(screen.Palette[(byte)i].G, screen.Palette[(byte)i].B)));

			if (StandInColours || brightest < 32)
				return null;

			// text in an area since cleared to its own colour (the screen wiped before the next) is gone, not hard to read
			if (around.Sum() > 0 && around[frontColor] * 10 >= around.Sum() * 9)
				return null;

			int closeEnough = 60 * brightest / 255;
			Avalonia.Media.Color front = screen.Palette[frontColor];
			int edge = 0, similar = 0;

			for (int i = 0; i < around.Length; i++)
			{
				if (around[i] == 0)
					continue;

				Avalonia.Media.Color c = screen.Palette[(byte)i];
				int dr = c.R - front.R, dg = c.G - front.G, db = c.B - front.B;
				edge += around[i];
				similar += ((dr * dr) + (dg * dg) + (db * db)) < closeEnough * closeEnough ? around[i] : 0;
			}

			if (edge > 0 && similar * 2 > edge)
			{
				int mostAround = Array.IndexOf(around, around.Max());
				return $"text hard to read (its colour is close to what is around it): {what} mostly on colour {mostAround}";
			}

			return null;
		}

		/// <summary>
		/// The game's state as JSON, for the test suites. Read while the game runs, so a value can be one step behind:
		/// the suites wait for the state they expect. changes counts the screen changes the host has seen.
		/// </summary>
		public static string DescribeState(OpenCiv1Game game, bool running, long changes, Exception? error)
		{
			System.Text.StringBuilder json = new System.Text.StringBuilder();

			static string Text(string value) => "\"" + System.Text.Encodings.Web.JavaScriptEncoder.Default.Encode(value) + "\"";

			int keys, clicks;

			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				keys = game.Keys.Count;
				clicks = game.MouseEvents.Count(e => e.Buttons != MouseButtonsEnum.None);
			}

			json.Append($"{{\"running\":{(running ? "true" : "false")},\"changes\":{changes},\"keys\":{keys},\"clicks\":{clicks}");
			json.Append($",\"menu\":{Text(Menu)},\"textBox\":{Text(TextBox)},\"waitingForKey\":{(WaitingForKey ? "true" : "false")},\"orders\":{(WaitingForOrders ? "true" : "false")},\"active\":{Text(ActiveUnit)},\"goTo\":{(game.GoToMode.Active ? game.GoToMode.Turns : -1)}");
			json.Append($",\"error\":{Text(error?.ToString() ?? "")}");
			json.Append($",\"idleMs\":{Math.Min(IdleMilliseconds, 999999)}");
			json.Append($",\"fading\":{(PaletteFading() || Blanking ? "true" : "false")}");
			json.Append($",\"animationMs\":{Math.Min(AnimationMilliseconds, 999999)}");
			json.Append($",\"page\":{Text(Page)}");
			json.Append($",\"fogOfWar\":{(game.GlobalPreferences.FogOfWar ? "true" : "false")}");
			json.Append($",\"classicGraphics\":{((CustomAssets.CanChooseGraphics && CustomAssets.ClassicGraphics) ? "true" : "false")}");
			json.Append($",\"draws\":{game.GameRNG.Draws}");

			int complete = json.Length;

			try
			{
				GameData data = game.GameData;
				int human = HumanPlayerOf(game);
				Player player = data.Players[human];

				json.Append($",\"year\":{data.Year},\"turn\":{data.TurnCount},\"difficulty\":{data.DifficultyLevel},\"earth\":{(game.Var_d76a_EarthMap ? "true" : "false")}");
				json.Append($",\"human\":{human},\"civilizations\":{data.AIOpponentCount + 1},\"nationality\":{player.NationalityID},\"nation\":{Text(player.Nation)},\"leader\":{Text(player.Name)}");
				json.Append(",\"units\":[");

				bool firstItem = true;

				foreach (Unit unit in player.Units)
				{
					if (unit.UnitType == UnitTypeEnum.None || unit.Position.X < 0)
						continue;

					string terrain = game.MapManagement.GetTerrainType(unit.Position.X, unit.Position.Y).ToString();
					json.Append($"{(firstItem ? "" : ",")}{{\"id\":{unit.ID},\"type\":{Text(unit.UnitType.ToString())},\"x\":{unit.Position.X},\"y\":{unit.Position.Y},\"terrain\":{Text(terrain)},\"active\":{(unit.ID == ActiveUnitID ? "true" : "false")}}}");
					firstItem = false;
				}

				// other players' units within 3 squares of the human's: the player, and the map's mark of a unit on the square
				json.Append("],\"near\":[");
				firstItem = true;

				for (int p = 0; p < game.GameData.PlayerCount; p++)
				{
					if (p == human)
						continue;

					foreach (Unit unit in data.Players[p].Units)
					{
						if (unit.UnitType == UnitTypeEnum.None || unit.Position.X < 0 ||
							!player.Units.Any(u => u.UnitType != UnitTypeEnum.None && u.Position.X >= 0 &&
								Math.Abs(u.Position.X - unit.Position.X) <= 3 && Math.Abs(u.Position.Y - unit.Position.Y) <= 3))
							continue;

						int marked = game.MapManagement.F0_2aea_14e0_GetCellActiveUnitPlayerID(unit.Position.X, unit.Position.Y);
						json.Append($"{(firstItem ? "" : ",")}{{\"type\":{Text(unit.UnitType.ToString())},\"player\":{p},\"x\":{unit.Position.X},\"y\":{unit.Position.Y},\"marked\":{marked}}}");
						firstItem = false;
					}
				}

				json.Append("],\"cities\":[");
				firstItem = true;

				for (int i = 0; i < data.Cities.Length; i++)
				{
					City city = data.Cities[i];

					if (city.Status == CityStatusEnum.Invalid || city.NameID == 0xff)
						continue;

					json.Append($"{(firstItem ? "" : ",")}{{\"id\":{i},\"name\":{Text(game.Actions.F0_2459_08c6_GetCityName(i))},\"player\":{city.PlayerID},\"x\":{city.Position.X},\"y\":{city.Position.Y},\"size\":{city.ActualSize},\"production\":{city.CurrentProductionID},\"shields\":{city.ShieldsCount}}}");
					firstItem = false;
				}

				json.Append(']');
			}
			catch (Exception e)
			{
				// the game changes its state while this reads it: the next report will be complete, and this one is without
				// the half of the details that was read
				json.Length = complete;
				json.Append($",\"stateError\":{Text(e.Message)}");
			}

			json.Append('}');

			return json.ToString();
		}

		/// <summary>The game's 320 x 200 screen as RGB bytes (3 per pixel, row by row), or null before there is a screen.</summary>
		/// <summary>
		/// The palette index at a point of screen 0 and its colour, as "index r g b" (for tests).
		/// </summary>
		public static string DescribePixel(OpenCiv1Game game, int x, int y)
		{
			lock (OpenCiv1Game.GraphicsLock)
			{
				GBitmap screen = game.Graphics.Screens.GetValueByKey(0);
				byte index = screen.Pixels[(y * screen.Width) + x];
				Avalonia.Media.Color color = screen.Palette[index];

				return $"{index} {color.R} {color.G} {color.B}";
			}
		}

		/// <summary>
		/// Test tool: gives the human player (or another player) a unit near the human's first unit, to look at it on the map.
		/// Returns the new unit's ID, or -1.
		/// </summary>
		public static int AddUnit(OpenCiv1Game game, string typeName, int dx, int dy, int player = -1)
		{
			if (!Enum.TryParse(typeName, true, out UnitTypeEnum type))
				return -1;

			int human = HumanPlayerOf(game);
			Unit? first = game.GameData.Players[human].Units.FirstOrDefault(u => u.UnitType != UnitTypeEnum.None);
			// with no unit (a saved game may have only cities), near the human's first city
			City? city = game.GameData.Cities.FirstOrDefault(c => c.Status != CityStatusEnum.Invalid && c.PlayerID == human);
			GPoint? origin = (first != null) ? first.Position : city?.Position;

			if (origin == null)
				return -1;

			int x = origin.Value.X + dx;
			int y = origin.Value.Y + dy;
			bool ship = type >= UnitTypeEnum.Trireme && type <= UnitTypeEnum.Transport;

			// a ship goes to the nearest sea, any other unit to the nearest land; never onto a square that already holds
			// units or a city (the game never stacks different players' units, and its stacks would get tangled)
			int owner = (player < 0) ? human : player;
			// nor next to another player's unit or city: that would make the two meet, and the game would open its dialog
			// inside this command, waiting for a key that cannot come (barbarians, player 0, never meet anyone: they may)
			int apart = (owner == 0) ? 0 : 1;
			bool Near(GPoint position, int px, int py, int reach) =>
				Math.Abs(game.MapManagement.AdjustXPosition(position.X - px + 40) - 40) <= reach && Math.Abs(position.Y - py) <= reach;
			bool Taken(int px, int py) =>
				game.GameData.Players.Select((p, id) => (p, id)).Any(o => o.p.Units.Any(u => u.UnitType != UnitTypeEnum.None &&
					Near(u.Position, px, py, (o.id == owner) ? 0 : apart))) ||
				game.GameData.Cities.Any(c => c.Status != CityStatusEnum.Invalid && Near(c.Position, px, py, (c.PlayerID == owner) ? 0 : apart));
			int best = int.MaxValue;

			{

				for (int j = -8; j <= 8; j++)
				{
					for (int i = -8; i <= 8; i++)
					{
						int px = game.MapManagement.AdjustXPosition(origin.Value.X + dx + i);
						int py = origin.Value.Y + dy + j;

						if (py > 0 && py < 49 && (game.MapManagement.GetTerrainType(px, py) == TerrainTypeEnum.Water) == ship &&
							(i * i) + (j * j) < best && !Taken(px, py))
						{
							best = (i * i) + (j * j);
							x = px;
							y = py;
						}
					}
				}
			}

			lock (OpenCiv1Game.GraphicsLock)
			{
				if (best == int.MaxValue)
					return -1;

				// without the advice on a first unit: it would wait, inside this command, for a key that cannot come
				bool advised = game.UnitManagement.Var_20f4;
				game.UnitManagement.Var_20f4 = true;

				try
				{
					return game.UnitManagement.F0_1866_0cf5_CreateUnit(owner, type, game.MapManagement.AdjustXPosition(x), y);
				}
				finally
				{
					game.UnitManagement.Var_20f4 = advised;
				}
			}
		}

				/// <summary>
		/// Test tool: adds improvements (TerrainImprovementFlagsEnum bits: 2 irrigation, 4 mines, 8 road, 16 railroad)
		/// to the square dx, dy from the human player's first unit, to look at them on the map. Returns false if there is no unit.
		/// </summary>
		/// <summary>
		/// Gives the first other leader a reason to send an emissary: a stronger enemy who is at peace with the human (help,
		/// war), or an advance that nobody else has (boast)
		/// </summary>
		private static string PrepareVisit(OpenCiv1Game game, string kind)
		{
			GameData data = game.GameData;
			int human = data.HumanPlayerID;
			int[] others = Enumerable.Range(1, data.PlayerCount - 1).Where(i => i != human && (data.ActiveCivilizations & (1 << i)) != 0).ToArray();

			if (others.Length < 2 || others[0] < human)
				return "no";

			int visitorID = others[0];
			int enemyID = others[^1];
			Player visitor = data.Players[visitorID];
			Player enemy = data.Players[enemyID];

			switch (kind)
			{
				case "help":
				case "war":
					foreach (int i in others)
					{
						visitor.Diplomacy[i] &= ~DiplomacyFlagsEnum.EverFought;
					}

					visitor.Diplomacy[human] &= ~DiplomacyFlagsEnum.EverFought;
					visitor.Diplomacy[enemyID] |= DiplomacyFlagsEnum.EverFought;
					enemy.Diplomacy[human] |= DiplomacyFlagsEnum.Peace;
					data.Players[human].Diplomacy[enemyID] |= DiplomacyFlagsEnum.Peace;
					visitor.MilitaryPower = 20;
					enemy.MilitaryPower = (short)((kind == "help") ? 400 : 30);
					visitor.Coins = 500;

					while ((data.TurnCount & 0x1f) != (visitorID * 4))
					{
						data.TurnCount++;
					}

					return "ok";

				case "boast":
					foreach (int i in others)
					{
						int navigation = (int)TechnologyAdvanceEnum.Navigation;
						data.Players[i].DiscoveredTechnologyFlags[navigation >> 4] |= (ushort)(1 << (navigation & 0xf));
						data.Players[i].ResearchProgress = 30000;
					}

					return "ok";

				default:
					return $"{data.Players[human].Coins} {visitor.Coins} {data.Players[human].Diplomacy[visitorID].HasFlag(DiplomacyFlagsEnum.Peace)} " +
						$"{data.Players[human].Diplomacy[enemyID].HasFlag(DiplomacyFlagsEnum.Peace)}";
			}
		}

		/// <summary>
		/// The human player researches a technology, with research enough for it: the next turn discovers it (a test tool)
		/// </summary>
		public static bool FinishResearch(OpenCiv1Game game, int technology)
		{
			if (technology < 0 || technology >= 72)
				return false;

			Player player = game.GameData.Players[HumanPlayerOf(game)];
			player.ResearchTechnologyID = (short)technology;
			player.ResearchProgress = 30000;

			return true;
		}

		/// <summary>
		/// The human's player (while the tribe is picked in a game of the original's size, HumanPlayerID is the nation: 1 to 15)
		/// </summary>
		private static int HumanPlayerOf(OpenCiv1Game game) =>
			game.GameData.IsBigGame ? game.GameData.HumanPlayerID : game.GameData.HumanPlayerID & 7;

		/// <summary>
		/// Runs a test command that changes the game (the desktop test runner's, and the browser's with ?test):
		/// addunit, addnear, disaster, endgame, research, produce, citysize, improve. Returns its answer, or null for
		/// another command.
		/// </summary>
		public static string? RunGameCommand(OpenCiv1Game game, string name, string argument)
		{
			switch (name)
			{
				case "addunit":
					// addunit TYPE DX DY [PLAYER]: a unit of the human player (or PLAYER) near the human's first unit (a test tool)
					string[] unit = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
					return AddUnit(game, unit[0], int.Parse(unit[1], System.Globalization.CultureInfo.InvariantCulture),
						int.Parse(unit[2], System.Globalization.CultureInfo.InvariantCulture),
						(unit.Length > 3) ? int.Parse(unit[3], System.Globalization.CultureInfo.InvariantCulture) : -1).ToString(System.Globalization.CultureInfo.InvariantCulture);

				case "view":
					// view X Y: the map is shown from this square on (a test tool)
					string[] corner = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
					game.MapManagement.F0_2aea_0008_DrawVisibleMap(game.GameData.HumanPlayerID,
						int.Parse(corner[0], System.Globalization.CultureInfo.InvariantCulture), int.Parse(corner[1], System.Globalization.CultureInfo.InvariantCulture));
					return "ok";

				case "unitstatus":
					// unitstatus UNIT STATUS[,STATUS...]: the human's unit number UNIT has this status (UnitStatusEnum names) (a test tool)
					string[] order = argument.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
					Unit ordered = game.GameData.Players[game.GameData.HumanPlayerID].Units[int.Parse(order[0], System.Globalization.CultureInfo.InvariantCulture)];
					ordered.Status = Enum.Parse<UnitStatusEnum>(order[1]);
					game.MapManagement.F0_2aea_11d4_DrawCellWithUnit(ordered.Position.X, ordered.Position.Y);
					return "ok";

				case "addnear":
					// addnear TYPE PLAYER: a human unit next to PLAYER's first city, at war with PLAYER (a test tool)
					string[] near = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
					return AddUnitNextToCity(game, near[0], int.Parse(near[1], System.Globalization.CultureInfo.InvariantCulture))
						.ToString(System.Globalization.CultureInfo.InvariantCulture);

				case "pictures":
					// pictures: the pictures the game has loaded, comma separated (a test suite's count of the screens it reached)
					lock (_shownPictures)
					{
						return string.Join(",", _shownPictures);
					}

				case "addship":
					// addship TYPE: a human ship on the water square nearest the human's first city that has another water
					// square beside it, free of units; gives "X Y TOX TOY", the ship's square and the one to sail to (a test tool)
					return AddShip(game, argument.Trim());

				case "disaster":
					// disaster N: disaster N (0 - 9) strikes the human's first city when the turn ends (a test tool)
					ForcedDisaster = int.Parse(argument, System.Globalization.CultureInfo.InvariantCulture);
					return "ok";

				case "citydisaster":
					// citydisaster KIND CITY: the end of turn's disaster draw (after turn 50) picks city CITY (an ID above 1, which
					// ends the draws, see GameEngine) and disaster KIND (a test tool, for the original comparison)
					string[] draw = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
					ForcedDisasterKind = int.Parse(draw[0], System.Globalization.CultureInfo.InvariantCulture);
					ForcedDisasterCity = int.Parse(draw[1], System.Globalization.CultureInfo.InvariantCulture);
					return "ok";

				case "battle":
					// battle 1|0: the next battle's draws make the attacker win (1) or lose (0) (a test tool)
					ForcedBattle = int.Parse(argument, System.Globalization.CultureInfo.InvariantCulture);
					return "ok";

				case "record":
					// record start [live]: records the screens an animation shows, from when the game takes the next key (the
					// screen then first; with live, the water's cycling colours as they are at each frame); record stop: stops and answers the number of frames; record save PATH: writes them, one after another,
					// to PATH (the desktop); record frame N: frame N in base64 (the browser) (a test tool)
					string[] record = argument.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);

					switch (record[0])
					{
						case "start":
							lock (recordedFrames)
							{
								recordedFrames.Clear();
							}

							Recording = false;
							recordLiveColors = record.Length > 1 && record[1] == "live";
							recordingArmed = true;
							return "ok";

						case "stop":
							Recording = false;
							recordingArmed = false;

							lock (recordedFrames)
							{
								return recordedFrames.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
							}

						case "save":
							lock (recordedFrames)
							{
								using (FileStream file = new(record[1], FileMode.Create))
								{
									foreach (byte[] frame in recordedFrames)
									{
										file.Write(frame);
									}
								}

								return recordedFrames.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);
							}

						case "frame":
							int frameNumber = int.Parse(record[1], System.Globalization.CultureInfo.InvariantCulture);

							lock (recordedFrames)
							{
								return (frameNumber >= 0 && frameNumber < recordedFrames.Count) ? Convert.ToBase64String(recordedFrames[frameNumber]) : "no";
							}
					}

					return "no";

				case "turn":
					// turn N: the game's turn count is N (a test tool: some events come only after a number of turns)
					game.GameData.TurnCount = short.Parse(argument, System.Globalization.CultureInfo.InvariantCulture);
					return "ok";

				case "independence":
					// independence PLAYER: PLAYER's first city declares independence (goes to the barbarians) when the turn
					// ends (a test tool)
					ForcedIndependence = int.Parse(argument, System.Globalization.CultureInfo.InvariantCulture);
					return "ok";

				case "endgame":
					// endgame space|rivalspace|conquest|defeat: the game ends that way when this turn ends (a test tool)
					return EndGame(game, argument.Trim()) ? "ok" : "no";

				case "know":
					// know TECH[,TECH...]: the human knows these technologies (TechnologyAdvanceEnum names; "-NAME" forgets one)
					// (a test tool: screens of a later age, chosen by what the player knows)
					return KnowTechnologies(game, argument) ? "ok" : "no";

				case "explore":
					// explore [X Y R;X Y R...]: the human has explored the whole world, or only the squares up to R from X, Y (a test tool)
					int[][] places = argument.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(place => place.Split(' ',
						StringSplitOptions.RemoveEmptyEntries).Select(word => int.Parse(word, System.Globalization.CultureInfo.InvariantCulture)).ToArray()).ToArray();

					for (int i = 0; i < 80 * 50; i++)
					{
						if (places.Length > 0 && !places.Any(place => Math.Abs((i % 80) - place[0]) <= place[2] && Math.Abs((i / 80) - place[1]) <= place[2]))
							continue;

						game.GameData.MapVisibility[i % 80, i / 80] |= (ushort)(1 << game.GameData.HumanPlayerID);
						// (what was built there, too)
						game.MapManagement.F0_2aea_1601_UpdateVisibleCellStatus(i % 80, i / 80);
					}

					foreach (City seen in game.GameData.Cities.Where(c => c.Status != CityStatusEnum.Invalid))
					{
						seen.VisibleSize = seen.ActualSize;
					}

					return "ok";

				case "palace":
					// palace PART:LEVEL[,PART:LEVEL...]: the human's palace has these parts (of 12) at these levels (a test tool)
					return SetPalaceLevels(game, argument) ? "ok" : "no";

				case "research":
					// research TECH: the human player researches TECH (a number), all but finished: the next turn discovers it (a test tool)
					return FinishResearch(game, int.Parse(argument, System.Globalization.CultureInfo.InvariantCulture)) ? "ok" : "no";

				case "produce":
					// produce ID: the human's first city builds ID (a unit, or a building as -1 - its number; wonders from -25) with all its shields (a test tool)
					return FinishProduction(game, int.Parse(argument, System.Globalization.CultureInfo.InvariantCulture)) ? "ok" : "no";

				case "citybuildings":
					// citybuildings ID[,ID...]: the human's first city has these improvements (1 - 21) and wonders (25 - 45) (a test tool)
					return AddCityBuildings(game, argument) ? "ok" : "no";

				case "citysize":
					// citysize N [CITY]: the human's first city (or city CITY) has N citizens (a test tool)
					string[] size = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
					return SetCitySize(game, int.Parse(size[0], System.Globalization.CultureInfo.InvariantCulture),
						(size.Length > 1) ? int.Parse(size[1], System.Globalization.CultureInfo.InvariantCulture) : -1) ? "ok" : "no";

				case "cityworkers":
					// cityworkers [N]: N citizens of the human's first city (all if not given) work land squares, the others
					// entertain, so its mood is what that makes it (unrest or celebration: the game reassigns a city's
					// citizens only when their number changes) (a test tool)
					return SetCityWorkers(game, (argument.Length > 0) ? int.Parse(argument, System.Globalization.CultureInfo.InvariantCulture) : -1) ? "ok" : "no";

				case "rates":
					// rates TAX SCIENCE: the human's tax and science rates, in tens of percent; the rest goes to luxuries (a test
					// tool: outside the government's limit when asked)
					string[] rates = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
					game.GameData.Players[HumanPlayerOf(game)].TaxRate = short.Parse(rates[0], System.Globalization.CultureInfo.InvariantCulture);
					game.GameData.Players[HumanPlayerOf(game)].ScienceTaxRate = short.Parse(rates[1], System.Globalization.CultureInfo.InvariantCulture);
					return "ok";

				case "citymood":
					// citymood: the human's first city's citizens, happy and unhappy, as the game counts them (a test tool)
					City? moodCity = FirstCity(game);

					if (moodCity == null)
						return "no";

					game.CityWorker.F0_1d12_0045_ProcessCityState(moodCity.ID, -1);
					return $"size {moodCity.ActualSize} happy {game.Var_70e2_CityHappyCitizenCount} unhappy {game.Var_70e4_CityUnhappyCitizenCount} " +
						$"luxuries {game.Var_70da_Arr[3]} difficulty {game.GameData.DifficultyLevel}";

				case "nopalace":
					// nopalace PLAYER: PLAYER's cities lose their palace (no city of theirs is a capital, so a diplomat may
					// incite one to revolt), and the human gets 30000 coins to pay for it (a test tool)
					int palacePlayer = int.Parse(argument, System.Globalization.CultureInfo.InvariantCulture);

					foreach (City city in game.GameData.Cities)
					{
						if (city.Status != CityStatusEnum.Invalid && city.PlayerID == palacePlayer)
						{
							city.RemoveImprovement(ImprovementEnum.Palace);
						}
					}

					game.GameData.Players[game.GameData.HumanPlayerID].Coins = 30000;
					return "ok";

				case "visit":
					// visit help|war|boast: the first other leader has a reason to send an emissary when this turn ends (boast: in
					// one of the next turns); visit state: the coins of the human and of that leader, and whether the human has a
					// peace treaty with that leader, and with the enemy (a test tool)
					return PrepareVisit(game, argument.Trim());

				case "terrain":
					// terrain X Y NAME[;X Y NAME...]: these squares become this terrain (TerrainTypeEnum names); the answer is the
					// number that decides where the special resources lie (a test tool: a map with every terrain in one view)
					foreach (string square in argument.Split(';', StringSplitOptions.RemoveEmptyEntries))
					{
						string[] words = square.Split(' ', StringSplitOptions.RemoveEmptyEntries);
						game.MapManagement.SetTerrainType(int.Parse(words[0], System.Globalization.CultureInfo.InvariantCulture),
							int.Parse(words[1], System.Globalization.CultureInfo.InvariantCulture), Enum.Parse<TerrainTypeEnum>(words[2]));
					}

					game.MapManagement.Renderer?.ForgetMap(game.MapManagement);
					return game.GameData.RandomSeed.ToString(System.Globalization.CultureInfo.InvariantCulture);

				case "year":
					// year N: it is this year, less than 0 for BC (a test tool)
					game.GameData.Year = short.Parse(argument, System.Globalization.CultureInfo.InvariantCulture);
					return "ok";

				case "nounits":
					// nounits PLAYER: PLAYER loses every unit, so its cities are not defended (a test tool)
					int unitsPlayer = int.Parse(argument, System.Globalization.CultureInfo.InvariantCulture);

					for (int i = 0; i < 128; i++)
					{
						if (game.GameData.Players[unitsPlayer].Units[i].UnitType != UnitTypeEnum.None)
						{
							game.UnitManagement.F0_1866_0f10_DeleteUnit(unitsPlayer, i);
						}
					}

					return "ok";

				case "originals":
					// originals PATH: at the title, the player's copy of the original game is taken from this folder or zip
					int originals = OriginalFiles.Import(argument);
					game.ShowTitleWith(true);

					return $"{originals} files";

				case "nocities":
					// nocities PLAYER: PLAYER's cities are gone (with nounits, a player who has lost) (a test tool)
					int citiesPlayer = int.Parse(argument, System.Globalization.CultureInfo.InvariantCulture);

					foreach (City city in game.GameData.Cities)
					{
						if (city.Status != CityStatusEnum.Invalid && city.PlayerID == citiesPlayer)
						{
							game.GameEngine.F0_1ade_018e_DeleteCity(city.ID, city.Position.X, city.Position.Y);
						}
					}

					return "ok";

				case "lastrival":
					// lastrival PLAYER: every civilization but the human's, the barbarians and PLAYER loses its cities and
					// units and leaves the game, so taking PLAYER's last city conquers the world (a test tool)
					int rival = int.Parse(argument, System.Globalization.CultureInfo.InvariantCulture);

					for (int playerID = 1; playerID < game.GameData.PlayerCount; playerID++)
					{
						if (playerID == rival || playerID == game.GameData.HumanPlayerID)
							continue;

						foreach (City city in game.GameData.Cities)
						{
							if (city.Status != CityStatusEnum.Invalid && city.PlayerID == playerID)
							{
								game.GameEngine.F0_1ade_018e_DeleteCity(city.ID, city.Position.X, city.Position.Y);
							}
						}

						for (int i = 0; i < 128; i++)
						{
							if (game.GameData.Players[playerID].Units[i].UnitType != UnitTypeEnum.None)
							{
								game.UnitManagement.F0_1866_0f10_DeleteUnit(playerID, i);
							}
						}

						game.GameData.ActiveCivilizations &= (short)~(1 << playerID);
					}

					return "ok";

				case "improve":
					// improve DX DY FLAGS: improvements on the square DX, DY from the human's first unit (a test tool)
					string[] work = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
					return AddImprovements(game, int.Parse(work[0], System.Globalization.CultureInfo.InvariantCulture),
						int.Parse(work[1], System.Globalization.CultureInfo.InvariantCulture),
						int.Parse(work[2], System.Globalization.CultureInfo.InvariantCulture)) ? "ok" : "no unit, or the rules do not allow it there";
			}

			return null;
		}

		/// <summary>
		/// For tests: a human unit of TYPE next to the first city of PLAYER, at war with the human (they have met, so the
		/// game opens no first meeting inside this command). Returns the new unit's ID, or -1.
		/// </summary>
		public static int AddUnitNextToCity(OpenCiv1Game game, string typeName, int player)
		{
			if (!Enum.TryParse(typeName, true, out UnitTypeEnum type) || player < 1 || player >= game.GameData.PlayerCount)
				return -1;

			int human = HumanPlayerOf(game);
			City? city = game.GameData.Cities.FirstOrDefault(c => c.Status != CityStatusEnum.Invalid && c.PlayerID == player);

			if (city == null || player == human)
				return -1;

			bool Free(int px, int py) =>
				game.MapManagement.GetTerrainType(px, py) != TerrainTypeEnum.Water &&
				!game.GameData.Players.Any(p => p.Units.Any(u => u.UnitType != UnitTypeEnum.None && u.Position.X == px && u.Position.Y == py)) &&
				!game.GameData.Cities.Any(c => c.Status != CityStatusEnum.Invalid && c.Position.X == px && c.Position.Y == py);

			for (int j = -1; j <= 1; j++)
			{
				for (int i = -1; i <= 1; i++)
				{
					int px = game.MapManagement.AdjustXPosition(city.Position.X + i);
					int py = city.Position.Y + j;

					if ((i != 0 || j != 0) && py > 0 && py < 49 && Free(px, py))
					{
						lock (OpenCiv1Game.GraphicsLock)
						{
							Player us = game.GameData.Players[human];
							Player them = game.GameData.Players[player];

							us.Diplomacy[player] = (us.Diplomacy[player] | DiplomacyFlagsEnum.Contact) & ~(DiplomacyFlagsEnum.Peace | DiplomacyFlagsEnum.Allied);
							them.Diplomacy[human] = (them.Diplomacy[human] | DiplomacyFlagsEnum.Contact) & ~(DiplomacyFlagsEnum.Peace | DiplomacyFlagsEnum.Allied);

							bool advised = game.UnitManagement.Var_20f4;
							game.UnitManagement.Var_20f4 = true;

							try
							{
								int unitID = game.UnitManagement.F0_1866_0cf5_CreateUnit(human, type, px, py);
								City? home = game.GameData.Cities.FirstOrDefault(c => c.Status != CityStatusEnum.Invalid && c.PlayerID == human);

								// a home city, as the game's own units have (a caravan's trade route is counted from it)
								if (unitID >= 0 && home != null)
								{
									game.GameData.Players[human].Units[unitID].HomeCityID = (short)home.ID;
								}

								return unitID;
							}
							finally
							{
								game.UnitManagement.Var_20f4 = advised;
							}
						}
					}
				}
			}

			return -1;
		}

		public static string AddShip(OpenCiv1Game game, string typeName)
		{
			City? city = FirstCity(game);

			if (!Enum.TryParse(typeName, true, out UnitTypeEnum type) || city == null)
				return "no";

			int human = HumanPlayerOf(game);

			bool Water(int px, int py) =>
				py > 0 && py < 49 && game.MapManagement.GetTerrainType(px, py) == TerrainTypeEnum.Water &&
				!game.GameData.Players.Any(p => p.Units.Any(u => u.UnitType != UnitTypeEnum.None && u.Position.X == px && u.Position.Y == py));

			// the squares around the city, ring by ring
			for (int ring = 1; ring <= 8; ring++)
			{
				for (int j = -ring; j <= ring; j++)
				{
					for (int i = -ring; i <= ring; i++)
					{
						if (Math.Max(Math.Abs(i), Math.Abs(j)) != ring)
							continue;

						int px = game.MapManagement.AdjustXPosition(city.Position.X + i);
						int py = city.Position.Y + j;

						if (!Water(px, py))
							continue;

						for (int direction = 1; direction <= 8; direction++)
						{
							int tx = game.MapManagement.AdjustXPosition(px + game.MoveDirections[direction].X);
							int ty = py + game.MoveDirections[direction].Y;

							if (Water(tx, ty))
							{
								lock (OpenCiv1Game.GraphicsLock)
								{
									// (without the game's advice on the new unit, which would wait for a key)
									bool advised = game.UnitManagement.Var_20f4;
									game.UnitManagement.Var_20f4 = true;

									try
									{
										int unitID = game.UnitManagement.F0_1866_0cf5_CreateUnit(human, type, px, py);

										if (unitID < 0)
											return "no";

										game.GameData.Players[human].Units[unitID].HomeCityID = (short)city.ID;
									}
									finally
									{
										game.UnitManagement.Var_20f4 = advised;
									}
								}

								return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{px} {py} {tx} {ty}");
							}
						}
					}
				}
			}

			return "no";
		}

		public static bool KnowTechnologies(OpenCiv1Game game, string names)
		{
			ushort[] flags = game.GameData.Players[HumanPlayerOf(game)].DiscoveredTechnologyFlags;

			foreach (string name in names.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
			{
				bool forget = name.StartsWith('-');

				if (!Enum.TryParse(name.TrimStart('-'), true, out TechnologyAdvanceEnum technology) || technology < 0 ||
					(int)technology >= flags.Length * 16)
					return false;

				int id = (int)technology;
				ushort bit = (ushort)(1 << (id & 0xf));

				lock (OpenCiv1Game.GraphicsLock)
				{
					flags[id >> 4] = (ushort)(forget ? (flags[id >> 4] & ~bit) : (flags[id >> 4] | bit));
				}
			}

			return true;
		}

		public static bool SetPalaceLevels(OpenCiv1Game game, string parts)
		{
			short[] levels = game.GameData.Players[HumanPlayerOf(game)].PalaceLevels;
			short[] styles = game.GameData.Players[HumanPlayerOf(game)].PalaceTypes;

			foreach (string part in parts.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
			{
				string[] values = part.Split(':');

				short style = 0;

				// (the third number, a building's style, can be left out)
				if (values.Length < 2 || values.Length > 3 || !int.TryParse(values[0], System.Globalization.CultureInfo.InvariantCulture, out int index) ||
					!short.TryParse(values[1], System.Globalization.CultureInfo.InvariantCulture, out short level) || index < 0 || index >= levels.Length ||
					(values.Length == 3 && (!short.TryParse(values[2], System.Globalization.CultureInfo.InvariantCulture, out style) || style < 0 || style > 2 || index >= styles.Length)))
					return false;

				lock (OpenCiv1Game.GraphicsLock)
				{
					levels[index] = level;

					if (values.Length == 3)
					{
						styles[index] = style;
					}
				}
			}

			return true;
		}

		/// <summary>
		/// For tests: the game ends when this turn ends, by the human's spaceship arriving at Alpha Centauri ("space"), by
		/// the human having conquered the planet ("conquest"), or by the human having nothing left ("defeat"). Returns false
		/// for another ending.
		/// </summary>
		public static bool EndGame(OpenCiv1Game game, string ending)
		{
			int human = HumanPlayerOf(game);

			lock (OpenCiv1Game.GraphicsLock)
			{
				switch (ending)
				{
					case "space":
						// launched, and arriving in the year after this turn (20 years on, early in the game)
						game.GameData.SpaceshipFlags |= GameData.ShipLaunched(human);
						game.GameData.Players[human].SpaceshipETAYear = (short)(game.GameData.Year + 20);
						return true;

					case "rivalspace":
						// another civilization's spaceship arrives in the year after this turn
						int rival = Enumerable.Range(1, 7).FirstOrDefault(p => p != human &&
							game.GameData.Cities.Any(c => c.Status != CityStatusEnum.Invalid && c.PlayerID == p));

						if (rival == 0)
							return false;

						game.GameData.SpaceshipFlags |= GameData.ShipLaunched(rival);
						game.GameData.Players[rival].SpaceshipETAYear = (short)(game.GameData.Year + 20);
						return true;

					case "defeat":
						// as if the human had no city and no settlers left: the human's next turn is the end
						ForcedDefeat = true;
						return true;

					case "conquest":
						// only the human and the barbarians are left
						game.GameData.ActiveCivilizations = (short)((1 << human) | 1);
						game.Var_dc48_GameEndType = 1;
						game.Var_b884 = 1;
						return true;

					default:
						return false;
				}
			}
		}

		/// <summary>
		/// For tests: the human's first city builds PRODUCTION (a unit's number, or a building's as the game stores it:
		/// -1 - its number, wonders from -25) with all the shields it needs, so it is done when the turn ends.
		/// </summary>
		public static bool FinishProduction(OpenCiv1Game game, int production)
		{
			City? city = FirstCity(game);

			if (city == null || production < -45 || production > 27)
				return false;

			city.CurrentProductionID = (sbyte)production;
			city.ShieldsCount = 999;          // the most the game keeps (more is taken for a broken save, and set to 0)

			return true;
		}

		/// <summary>
		/// For tests: the human's first city has the given improvements (1 - 21) and wonders (25 - 45)
		/// </summary>
		public static bool AddCityBuildings(OpenCiv1Game game, string buildings)
		{
			City? city = FirstCity(game);

			if (city == null)
				return false;

			foreach (string building in buildings.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
			{
				if (!int.TryParse(building, out int id) || id < 1 || id > 45 || (id > 21 && id < 25))
					return false;

				if (id > 24)
					game.GameData.WonderCityID[id - 24] = (short)Array.IndexOf(game.GameData.Cities, city);
				else
					city.AddImprovement((ImprovementEnum)id);
			}

			return true;
		}

		/// <summary>
		/// For tests: the human's first city has SIZE citizens, and no food stored
		/// </summary>
		public static bool SetCitySize(OpenCiv1Game game, int size, int cityID = -1)
		{
			City? city = (cityID >= 0 && cityID < game.GameData.Cities.Length && game.GameData.Cities[cityID].Status != CityStatusEnum.Invalid) ?
				game.GameData.Cities[cityID] : FirstCity(game);

			if (city == null || size < 1 || size > 30)
				return false;

			city.ActualSize = (sbyte)size;
			city.VisibleSize = (sbyte)size;
			city.FoodCount = 0;               // a city starving after a size given by this would go on losing settlers

			return true;
		}

		public static bool SetCityWorkers(OpenCiv1Game game, int workers = -1)
		{
			City? city = FirstCity(game);

			if (city == null)
				return false;

			// the city's own square (bit 20) and as many land squares of the 20 around it as there are workers
			uint flags = 0x100000;
			int left = (workers < 0) ? city.ActualSize : Math.Min(workers, city.ActualSize);

			for (int i = 0; i < 20 && left > 0; i++)
			{
				int x = game.MapManagement.AdjustXPosition(city.Position.X + game.CityOffsets[i].X);
				int y = city.Position.Y + game.CityOffsets[i].Y;

				if (y >= 0 && y < 50 && game.MapManagement.GetTerrainType(x, y) != TerrainTypeEnum.Water)
				{
					flags |= (uint)(1 << i);
					left--;
				}
			}

			city.WorkerFlags = flags;
			city.SpecialWorkerFlags = 0;

			return left == 0;
		}

		private static City? FirstCity(OpenCiv1Game game)
		{
			int human = HumanPlayerOf(game);

			return game.GameData.Cities.FirstOrDefault(c => c.Status != CityStatusEnum.Invalid && c.PlayerID == human);
		}

		public static bool AddImprovements(OpenCiv1Game game, int dx, int dy, int flags)
		{
			Unit? first = game.GameData.Players[HumanPlayerOf(game)].Units.FirstOrDefault(u => u.UnitType != UnitTypeEnum.None);

			if (first == null)
				return false;

			int x = game.MapManagement.AdjustXPosition(first.Position.X + dx);
			int y = Math.Clamp(first.Position.Y + dy, 0, 49);

			// as in the game: nothing is built on the sea
			TerrainTypeEnum terrain = game.MapManagement.GetTerrainType(x, y);

			if (terrain == TerrainTypeEnum.Water)
				return false;

			// irrigated is only a square with water beside it, and a road crosses a river only with Bridge Building
			if ((flags & (int)TerrainImprovementFlagsEnum.Irrigation) != 0 && !game.MapManagement.CanIrrigateCell(x, y))
				return false;

			if ((flags & (int)(TerrainImprovementFlagsEnum.Road | TerrainImprovementFlagsEnum.RailRoad)) != 0 && terrain == TerrainTypeEnum.River &&
				!game.GameEngine.F0_1ade_22b5_PlayerHasTechnology(HumanPlayerOf(game), TechnologyAdvanceEnum.BridgeBuilding))
				return false;

			lock (OpenCiv1Game.GraphicsLock)
			{
				foreach (TerrainImprovementFlagsEnum flag in new[] { TerrainImprovementFlagsEnum.Irrigation, TerrainImprovementFlagsEnum.Mines,
					TerrainImprovementFlagsEnum.Road, TerrainImprovementFlagsEnum.RailRoad, TerrainImprovementFlagsEnum.Fortress,
					TerrainImprovementFlagsEnum.Pollution })
				{
					if ((flags & (int)flag) != 0)
						game.MapManagement.F0_2aea_1653_SetTerrainImprovements(x, y, flag);
				}

				game.MapManagement.F0_2aea_1601_UpdateVisibleCellStatus(x, y);
			}

			return true;
		}

				public static byte[]? ScreenRgb(OpenCiv1Game game)
		{
			if (!game.Graphics.Screens.ContainsKey(0))
				return null;

			lock (OpenCiv1Game.GraphicsLock)
			{
				GBitmap screen = game.Graphics.Screens.GetValueByKey(0);
				byte[] rgb = new byte[screen.Width * screen.Height * 3];

				for (int i = 0; i < screen.Width * screen.Height; i++)
				{
					Avalonia.Media.Color color = screen.Palette[screen.Pixels[i]];
					rgb[i * 3] = color.R;
					rgb[(i * 3) + 1] = color.G;
					rgb[(i * 3) + 2] = color.B;
				}

				return rgb;
			}
		}
	}
}
