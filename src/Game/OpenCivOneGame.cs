using Avalonia.Controls;
using Avalonia.Media;
using IRB.RNG;
using OpenCiv1.Graphics;
using OpenCiv1.UI;
using SkiaSharp;
using System.Diagnostics;

namespace OpenCiv1
{
	public partial class OpenCiv1Game
	{
		public static readonly GPoint InvalidPosition = new GPoint(-1);

		/// <summary>
		/// The map square of the unit that waits for the player's orders, or InvalidPosition (the zoomed map follows it)
		/// </summary>
		public GPoint MapFocus { get; set; } = new GPoint(-1);

		//private static bool enableLog = false;

		private Window mainWindow;

		#region Game object definitions
		private StartGame startGame;
		private Animations animations;
		private CommonTools commonTools;
		private GameEngine gameEngine;
		private MenuBoxDialog menuBoxDialog;
		private PlayerTurn playerTurn;
		private DrawTools drawTools;
		private ImageTools imageTools;
		private LanguageTools languageTools;
		private MapManagement mapManagement;
		private UnitManagement unitManagement;
		private UnitGoTo unitGoTo;
		private GoToMode goToMode;
		private Actions actions;
		private AIEngine aiEngine;
		private CityWorker cityWorker;
		private AttackActions attackActions;
		private Diplomacy diplomacy;
		private Menus menus;
		private MainIntro mainIntro;
		private LeaderInteraction leaderInteraction;
		private MapInitAndIntro mapInitAndIntro;
		private Help help;
		private LoadAndSave loadAndSave;
		private HallOfFame hallOfFame;
		private StartGameMenu startGameMenu;
		private TextBoxDialogues textBoxDialogues;
		private Encyclopedia encyclopedia;
		private News news;
		private CityView cityView;
		private Spaceship spaceship;
		private DiplomatActions diplomatActions;
		private Replay replay;
		private Reports reports;
		private Palace palace;
		private ShowDebugDetails showDebugDetails;
		private Secession secession;
		private GDriver graphics;
		private NSound sound;
		#endregion

		private static string gameResourcePath = "";
		private static string gameMainPath = "";
		private static string gameSavePath = "";

		private GlobalPreferences globalPreferences;
		private GameData gameData;
		private bool applicationExit = false;

		private MT19937 gameRNG = new MT19937();

		/// <summary>
		/// The bots that play the computer's civilizations, by player; null (the default) for the original's AI.
		/// </summary>
		public Bots.IBot?[] Bots { get; } = new Bots.IBot?[GameData.MaxCivilizations + 1];

		/// <summary>
		/// A game of computer players alone, for the arena (tests/Arena): nothing is drawn, nothing waits for a player,
		/// and the barbarians (player 0) take the place of the human, so that the rules treat all civilizations alike.
		/// </summary>
		public bool BotsOnly { get; set; }

		/// <summary>A bot in the human player's place, or null. Only in a game without a window (<see cref="BotsOnly"/>).</summary>
		public Bots.PlayerSeat? Seat { get; set; }

		/// <summary>The player whose spaceship arrived in a game of bots alone, or -1.</summary>
		public int BotsSpaceWinner { get; set; } = -1;

		// Graphics
		public static readonly object GraphicsLock = new();

		// when the game began to draw the whole map view (Environment.TickCount64), or 0
		private long mapDrawingSince = 0;

		/// <summary>
		/// The game is drawing the whole map view: what is on the window stays there until it is finished, or the new map would
		/// be seen to come in column by column. (Not for long: a very slow drawing is shown as it goes.)
		/// </summary>
		public bool IsDrawingMap
		{
			get
			{
				long since = Volatile.Read(ref this.mapDrawingSince);

				return since != 0 && Environment.TickCount64 - since < 1500;
			}
			set
			{
				// (the window may just be copying the screen, which takes a while in the browser: what is drawn next must not get into
				// that copy, or a walking unit is seen half erased)
				lock (GraphicsLock)
				{
					Volatile.Write(ref this.mapDrawingSince, value ? Environment.TickCount64 : 0);
				}
			}
		}

		// Keyboard
		public static readonly object KeyboardAndMouseLock = new();
		private Queue<int> keys = new Queue<int>();

		// Mouse
		private List<MouseEvent> mouseEvents = new List<MouseEvent>();
		private MouseEvent lastMouseEvent = new MouseEvent(new GPoint(160, 100), MouseButtonsEnum.None);

		static OpenCiv1Game()
		{
			char separator = Path.DirectorySeparatorChar;
			string userProfilePath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

#if DEBUG
			if (Environment.OSVersion.Platform == PlatformID.Win32NT)
			{
				gameResourcePath = $"C:{separator}Dos{separator}Civ1{separator}";
			}
			else
			{
				gameResourcePath = $"{userProfilePath}{separator}Dos{separator}Civ1{separator}";
			}
#else
			// (not the assembly's location: that is empty in the downloads, which are a single program file)
			gameResourcePath = $"{AppContext.BaseDirectory.TrimEnd(separator)}{separator}";
#endif

			// The game data folder can be overridden, for example to try a reduced set of game files
			string? resourcePathOverride = Environment.GetEnvironmentVariable("OPENCIV1_DATA");

			if (!string.IsNullOrEmpty(resourcePathOverride))
			{
				gameResourcePath = resourcePathOverride.EndsWith(separator) ? resourcePathOverride : $"{resourcePathOverride}{separator}";
			}

			gameMainPath = $"{userProfilePath}{separator}Games{separator}OpenCiv1";
			gameSavePath = $"{gameMainPath}{separator}Saves";

		}

		public OpenCiv1Game(Window mainWindow)
		{
			this.mainWindow = mainWindow;
			/*this.oLog = new LogWrapper($"{VCPU.AssemblyPath}Log.txt", enableLog);
			this.oInterruptLog = new LogWrapper($"{VCPU.AssemblyPath}InterruptLog.txt", enableLog);
			this.oGoToLog = new LogWrapper($"{VCPU.AssemblyPath}GoToLog.txt", enableLog);*/

			this.gameData = new GameData();

			try
			{
				if (!Path.Exists(OpenCiv1Game.MainPath))
				{
					Directory.CreateDirectory(OpenCiv1Game.MainPath);
				}

				if (!Path.Exists(OpenCiv1Game.SavePath))
				{
					Directory.CreateDirectory(OpenCiv1Game.SavePath);
				}
			}
			catch (Exception e)
			{
				throw new Exception($"Could not create necessary game paths. The error is '{e.Message}'");
			}

			this.globalPreferences = GlobalPreferences.DeSerializeFromJSON(this, OpenCiv1Game.MainPath);
			CustomAssets.ClassicGraphics = this.globalPreferences.ClassicGraphics;

			// the wide map view: wider screens, with the drawing limits to match (the browser page and tests choose it with OPENCIV1_WIDE=1)
			ScreenWidth = (this.globalPreferences.WideMap || Environment.GetEnvironmentVariable("OPENCIV1_WIDE") == "1") ? 352 : 320;
			this.Var_aa_Screen0_Rectangle.Width = ScreenWidth - 1;
			this.Var_19d4_Screen1_Rectangle.Width = ScreenWidth - 1;
			this.Var_19e8_Screen2_Rectangle.Width = ScreenWidth - 1;

			#region Initialize game objects
			this.graphics = new GDriver(this);
			this.sound = new NSound(this);

			this.startGame = new StartGame(this);
			this.animations = new Animations(this);
			this.commonTools = new CommonTools(this);
			this.gameEngine = new GameEngine(this);
			this.menuBoxDialog = new MenuBoxDialog(this);
			this.playerTurn = new PlayerTurn(this);
			this.drawTools = new DrawTools(this);
			this.imageTools = new ImageTools(this);
			this.languageTools = new LanguageTools(this);
			this.mapManagement = new MapManagement(this);
			this.unitManagement = new UnitManagement(this);
			this.unitGoTo = new UnitGoTo(this);
			this.goToMode = new GoToMode(this);
			this.actions = new Actions(this);
			this.aiEngine = new AIEngine(this);
			this.cityWorker = new CityWorker(this);
			this.attackActions = new AttackActions(this);
			this.diplomacy = new Diplomacy(this);
			this.menus = new Menus(this);
			this.mainIntro = new MainIntro(this);
			this.leaderInteraction = new LeaderInteraction(this);
			this.mapInitAndIntro = new MapInitAndIntro(this);
			this.help = new Help(this);
			this.loadAndSave = new LoadAndSave(this);
			this.hallOfFame = new HallOfFame(this);
			this.startGameMenu = new StartGameMenu(this);
			this.textBoxDialogues = new TextBoxDialogues(this);
			this.encyclopedia = new Encyclopedia(this);
			this.news = new News(this);
			this.cityView = new CityView(this);
			this.spaceship = new Spaceship(this);
			this.diplomatActions = new DiplomatActions(this);
			this.replay = new Replay(this);
			this.reports = new Reports(this);
			this.palace = new Palace(this);
			this.showDebugDetails = new ShowDebugDetails(this);
			this.secession = new Secession(this);
			#endregion

			// play against a bot (see tests/Arena/README.md)
			if (Environment.GetEnvironmentVariable("OPENCIV1_BOT") is string bot && bot.Length > 0)
			{
				for (int i = 1; i < this.GameData.PlayerCount; i++)
				{
					this.Bots[i] = global::OpenCiv1.Bots.BotList.Create(bot);
				}
			}

			/*string[] aFiles = Directory.GetFiles(this.oParent.ResourcePath, "*.pic");

			for (int i = 0; i < aFiles.Length; i++)
			{
				WriteImage(aFiles[i], @"Z:\Civilization\Images\" + Path.GetFileNameWithoutExtension(aFiles[i]) + ".png");
			}*/

			/*byte[] palette;
			var colors = GBitmap.ReadPaletteFromPICFile(@"Z:\Games\Civilization\Civ I\Dos\Installed\CIV1.5\sp256.pal", out palette);

			StreamWriter writer = new StreamWriter("palette.txt");

			for (int i = 0; i < colors.Count; i++)
			{
				Color colour = colors[i].Value;

				writer.WriteLine($"new Color(0, {colour.R}, {colour.G}, {colour.B}),");
			}

			writer.Close();*/
		}

		private void WriteImage(string fileIn, string fileOut)
		{
			byte[] palette;
			GBitmap? originalBitmap = GBitmap.FromPICFile(fileIn, out palette, true);

			if (originalBitmap != null)
			{
				int width = originalBitmap.Width;
				int height = originalBitmap.Height;
				SKBitmap skBitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);

				for (int y = 0; y < height; y++)
				{
					for (int x = 0; x < width; x++)
					{
						Color color = originalBitmap.Palette[originalBitmap.GetPixel(x, y)];

						skBitmap.SetPixel(x, y, new SKColor(color.R, color.G, color.B));
					}
				}

				FileStream output = new FileStream(fileOut, FileMode.Create);
				skBitmap.Encode(output, SKEncodedImageFormat.Png, 80);
				output.Close();
			}
		}

		public void Start()
		{
			#region Check if all game resources are present
			// Check for Default directory and individual Resource files
			if (!string.IsNullOrEmpty(OpenCiv1Game.ResourcePath) && !Directory.Exists(OpenCiv1Game.ResourcePath))
			{
				throw new ResourceMissingException($"Resource path not found at '{OpenCiv1Game.ResourcePath}'.");
			}

			// Files the game can not run without, from the original game or the replacement art (CustomAssets):
			// the map and unit graphics, the Earth map, the palace, city view, difficulty and spaceship screens, the mouse
			// pointer, and the texts (with built-in replacements). A missing picture of any other screen is shown blank,
			// and the opening story is skipped without its pictures.
			string[] aResourceFiles = new string[] {
				"map.pic", "sp257.pic", "sp299.pic", "ter257.pic", "torch.pic", "sp256.pal", "sp257.pal",
				"castle0.pic", "castle1.pic", "castle2.pic", "castle3.pic", "castle4.pic", "cback.pic", "cbacks1.pic", "cbacks2.pic", "cbacks3.pic",
				"cbrush0.pic", "cbrush1.pic", "cbrush2.pic", "cbrush3.pic", "cbrush4.pic", "cbrush5.pic", "sad.pic",
				"hill.pic", "citypix1.pic", "citypix2.pic", "citypix3.pic", "wonders.pic", "wonders2.pic",
				"diffs.pic", "docker.pic",
				"blurb0.txt", "blurb1.txt", "blurb2.txt", "blurb3.txt", "blurb4.txt",
				"error.txt", "help.txt", "king.txt", "produce.txt", "story.txt"
			};

			for (int i = 0; i < aResourceFiles.Length; i++)
			{
				string sFilePath = OriginalFiles.PathOf(aResourceFiles[i]);

				// a picture may be replaced by custom artwork, the two main palettes are built in,
				// and the text files have built-in replacement texts (see FallbackTexts)
				if (!File.Exists(sFilePath) && !ResourceExists(aResourceFiles[i]) && !IsBuiltInPalette(aResourceFiles[i]) &&
					!FallbackTexts.Exists(aResourceFiles[i]))
				{
					throw new ResourceMissingException($"Missing resource file {sFilePath}. Please ensure that the file exists at specified path.");
				}
			}

			#endregion

			// Call our StartGame function
			this.StartGame.StartMainGame();

			this.Exit(0);
		}

		/// <summary>
		/// The title screen is to be drawn again, with the other pictures (see ShowTitleWith)
		/// </summary>
		public volatile bool TitleChanged = false;

		/// <summary>
		/// Changes to the original game's pictures or to the new ones while the title screen shows (called from the window's thread)
		/// </summary>
		public void ShowTitleWith(bool classicGraphics)
		{
			CustomAssets.ClassicGraphics = classicGraphics;
			this.globalPreferences.ClassicGraphics = classicGraphics;
			this.globalPreferences.SerializeToJSON(this, MainPath);
			this.TitleChanged = true;

			// out of the title's menu, which then sees the change
			lock (KeyboardAndMouseLock)
			{
				this.Keys.Enqueue(0x1b);
			}
		}

		public void Exit(int code)
		{
			//this.oParent.Log.WriteLine($"Exiting program with code {code}");

			throw new ApplicationExitException();
			//Environment.Exit(code);
		}

		public void OnApplicationExit()
		{
			this.applicationExit = true;
		}

		/// <summary>
		/// Normalizes DOS file names and removes leading drive letter if present
		/// </summary>
		/// <param name="path"></param>
		/// <returns></returns>
		/// <summary>
		/// True if the given original resource file (for example KING00.PIC) exists in the resource folder,
		/// or if it is a picture that custom artwork replaces.
		/// </summary>
		public static bool ResourceExists(string fileName)
		{
			string path = OriginalFiles.PathOf(fileName);

			return CustomAssets.OriginalExists(path) || CustomAssets.IsStandalone(path);
		}

		/// <summary>
		/// True for the main game palettes (SP256.PAL and SP257.PAL), which match the built-in default palette
		/// and are used from it when the files are missing.
		/// </summary>
		public static bool IsBuiltInPalette(string fileName)
		{
			string name = Path.GetFileName(GetDOSFileName(fileName)).ToUpperInvariant();

			return name == "SP256.PAL" || name == "SP257.PAL";
		}

		public static string GetDOSFileName(string path)
		{
			string filename = path;

			if (filename.IndexOf(':') == 1)
			{
				filename = filename.Substring(2);
			}

			if (filename.IndexOf('\\') > 0)
			{
				filename = filename.Substring(filename.LastIndexOf('\\') + 1);
			}

			return filename.ToUpper();
		}

		/// <summary>
		/// Tests if a key press is available to consume
		/// </summary>
		/// <returns></returns>
		public int kbhit()
		{
			if (this.applicationExit)
			{
				throw new ApplicationExitException();
			}

			if (this.keys.Count > 0)
				return -1;

			TestProbe.WaitingForInput();

			return 0;
		}

		/// <summary>
		/// Where the mouse pointer was last seen
		/// </summary>
		public GPoint MousePosition
		{
			get
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					return this.lastMouseEvent.Position;
				}
			}
		}

		/// <summary>
		/// Gets the key press from buffer
		/// </summary>
		/// <returns></returns>
		public int getch()
		{
			if (this.applicationExit)
			{
				throw new ApplicationExitException();
			}

			while (this.keys.Count == 0)
			{
				if (this.applicationExit)
				{
					throw new ApplicationExitException();
				}

				TestProbe.WaitingForInput();

				Thread.Sleep(100);
			}

			int key;

			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				key = this.keys.Dequeue();
			}

			TestProbe.KeyTaken(this);

			return key;
		}

		public MouseEvent PeekMouseEvent()
		{
			if (this.applicationExit)
			{
				throw new ApplicationExitException();
			}

			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				if (this.mouseEvents.Count > 0)
				{
					MouseEvent mouseEvent = this.mouseEvents[0];

					// We can safely remove mouse movement event
					if (mouseEvent.Buttons == MouseButtonsEnum.None)
					{
						this.mouseEvents.RemoveAt(0);
						this.lastMouseEvent = mouseEvent;
					}
					
					return mouseEvent;
				}

				return this.lastMouseEvent;
			}
		}

		public bool HasNewMouseEvent()
		{
			if (this.applicationExit)
			{
				throw new ApplicationExitException();
			}

			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				if (this.mouseEvents.Count > 0)
				{
					return true;
				}

				return false;
			}
		}

		public MouseEvent GetMouseEvent()
		{
			if (this.applicationExit)
			{
				throw new ApplicationExitException();
			}

			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				if (this.mouseEvents.Count > 0)
				{
					MouseEvent mouseEvent = this.mouseEvents[0];
					this.mouseEvents.RemoveAt(0);
					this.lastMouseEvent = mouseEvent;

					return mouseEvent;
				}

				return this.lastMouseEvent;
			}
		}

		/// <summary>
		/// Clears the mouse buffer and ensures no mouse button is pressed
		/// </summary>
		public void ClearMouseEventsAndEnsureNoMouseButtonIsPressed()
		{
			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				if (this.mouseEvents.Count > 0)
				{
					this.lastMouseEvent = this.mouseEvents[this.mouseEvents.Count - 1];
				}

				this.mouseEvents.Clear();
			}

			while (this.GetMouseEvent().Buttons != MouseButtonsEnum.None) { Thread.Sleep(1); }
		}

		public Window MainWindow { get => this.mainWindow; }

		public GameData GameData { get => this.gameData; }

		public static string ResourcePath { get => gameResourcePath; }

		public static string MainPath { get => gameMainPath; }

		public static string SavePath { get => gameSavePath; }

		public GlobalPreferences GlobalPreferences { get => this.globalPreferences; }

		public bool ApplicationExit { get => this.applicationExit; }

		public Queue<int> Keys
		{
			get { return this.keys; }
		}

		public List<MouseEvent> MouseEvents
		{
			get { return this.mouseEvents; }
		}

		public MT19937 GameRNG { get => this.gameRNG; set => this.gameRNG = value; }

		/// <summary>
		/// The random numbers of animations drawn frame by frame (a leader's face, the spaceship's stars): the original drew
		/// them from the game's numbers, so how long a picture stayed up changed the game's later draws; on their own they
		/// change no rule, and the game plays the same at any speed.
		/// </summary>
		public MT19937 AnimationRNG { get; } = new MT19937(1);

		#region Logs
		/*public LogWrapper Log
		{
			get { return this.oLog; }
		}

		public LogWrapper InterruptLog
		{
			get { return this.oInterruptLog; }
		}

		public LogWrapper GoToLog
		{
			get { return this.oGoToLog; }
		}

		public static void LogUnit(OpenCiv1Game game, LogWrapper log, int playerID, int unitID, int humanPlayerID)
		{
			if (playerID >= game.GameData.Players.Length || unitID >= game.GameData.Players[playerID].Units.Length)
			{
				log.WriteLine($"// Illegal indexes, PlayerID: {playerID}{((playerID == humanPlayerID) ? " (Human player)" : "")}, UnitID: {unitID}");
			}
			else
			{
				Unit unit = game.GameData.Players[playerID].Units[unitID];

				log.WriteLine($"// Player[{playerID}{((playerID == humanPlayerID) ? " (Human player)" : "")}].Unit[{unitID}] = {{TypeID: {unit.UnitType}, Status: {unit.Status}, Position: {unit.Position}, GoTo: {unit.GoToDestination}}}");
			}
		}*/
		#endregion

		#region Game objects
		public StartGame StartGame { get => this.startGame; }

		public CommonTools CommonTools { get => this.commonTools; }

		public Animations Animations { get => this.animations; }

		public GameEngine GameEngine { get => this.gameEngine; }

		public MenuBoxDialog MenuBoxDialog { get => this.menuBoxDialog; }

		public PlayerTurn PlayerTurn { get => this.playerTurn; }

		public DrawTools DrawTools { get => this.drawTools; }

		public ImageTools ImageTools { get => this.imageTools; }

		public LanguageTools LanguageTools { get => this.languageTools; }

		public MapManagement MapManagement { get => this.mapManagement; }

		public UnitManagement UnitManagement { get => this.unitManagement; }

		public UnitGoTo UnitGoTo { get => this.unitGoTo; }

		public GoToMode GoToMode { get => this.goToMode; }

		public Actions Actions { get => this.actions; }

		public AIEngine AIEngine { get => this.aiEngine; }

		public CityWorker CityWorker { get => this.cityWorker; }

		public AttackActions AttackActions { get => this.attackActions; }

		public Diplomacy Diplomacy { get => this.diplomacy; }

		public Menus Menus { get => this.menus; }

		public MainIntro MainIntro { get => this.mainIntro; }

		public LeaderInteraction LeaderInteraction { get => this.leaderInteraction; }

		public MapInitAndIntro MapInitAndIntro { get => this.mapInitAndIntro; }

		public Help Help { get => this.help; }

		public LoadAndSave LoadAndSave { get => this.loadAndSave; }

		public HallOfFame HallOfFame { get => this.hallOfFame; }

		public StartGameMenu StartGameMenu { get => this.startGameMenu; }

		public TextBoxDialogues TextBoxDialogues { get => this.textBoxDialogues; }

		public Encyclopedia Encyclopedia { get => this.encyclopedia; }

		public News News { get => this.news; }

		public CityView CityView { get => this.cityView; }

		public Spaceship Spaceship { get => this.spaceship; }

		public DiplomatActions DiplomatActions { get => this.diplomatActions; }

		public Replay Replay { get => this.replay; }

		public Reports Reports { get => this.reports; }

		public Palace Palace { get => this.palace; }

		public ShowDebugDetails ShowDebugDetails { get => this.showDebugDetails; }

		public Secession Secession { get => this.secession; }

		public GDriver Graphics { get => this.graphics; }

		public NSound Sound { get => this.sound; }
		#endregion
	}
}
