using OpenCiv1.Graphics;

namespace OpenCiv1
{
	partial class OpenCiv1Game
	{
		#region Global variables
		public GSize ScreenSize = new GSize(320, 200);

		public GPoint[] CityOffsets = { 
			new GPoint(0, -1), new GPoint(1, 0), new GPoint(0, 1), new GPoint(-1, 0), 
			new GPoint(1, -1), new GPoint(1, 1), new GPoint(-1, 1), new GPoint(-1, -1), 
			new GPoint(0, -2), new GPoint(2, 0), new GPoint(0, 2), new GPoint(-2, 0), 
			new GPoint(-1, -2), new GPoint(1, -2), new GPoint(2, -1), new GPoint(2, 1),
			new GPoint(1, 2), new GPoint(-1, 2), new GPoint(-2, 1), new GPoint(-2, -1), 
			new GPoint(0, 0) }; // size is 21

		public GPoint[] MoveDirections = {
			new GPoint(0, 0), new GPoint(0, -1), new GPoint(1, -1), // 1
			new GPoint(1, 0), new GPoint(1, 1), new GPoint(0, 1), 
			new GPoint(-1, 1), new GPoint(-1, 0), new GPoint(-1, -1), 
			new GPoint(0, -2), new GPoint(1, -2), new GPoint(2, -1), // 2, starts at index 9
			new GPoint(2, 0), new GPoint(2, 1), new GPoint(1, 2), 
			new GPoint(0, 2), new GPoint(-1, 2), new GPoint(-2, 1), 
			new GPoint(-2, 0), new GPoint(-2, -1), new GPoint(-1, -2), 
			new GPoint(2, 2), new GPoint(2, -2), new GPoint(-2, -2), 
			new GPoint(-2, 2),
			new GPoint(0, -3), new GPoint(1, -3), new GPoint(2, -3), // 3, starts at index 25
			new GPoint(3, -2), new GPoint(3, -1), new GPoint(3, 0), 
			new GPoint(3, 1), new GPoint(3, 2), new GPoint(2, 3), 
			new GPoint(1, 3), new GPoint(0, 3), new GPoint(-1, 3), 
			new GPoint(-2, 3), new GPoint(-3, 2), new GPoint(-3, 1), 
			new GPoint(-3, 0), new GPoint(-3, -1), new GPoint(-3, -2), 
			new GPoint(-2, -3), new GPoint(-1, -3), new GPoint(3, 3), 
			new GPoint(3, -3), new GPoint(-3, 3), new GPoint(-3, -3)}; // size is 49

		public bool RefreshScreenMap = false;

		public int[] Array_3938_NationalityIDToLeaderID = { 3, 10, 7, 12, 1, 4, 13, 2, 3, 8, 3, 11, 9, 6, 0, 5 };

		// the font a leader speaks in (+ 8), by nationality (16 nations; the table that follows is by leader). The
		// original has 0xb0 for the Romans, not a font; 0 here
		public int[] Array_36fa_0_LeaderFontID = { 0, 0, 1, 2, 1, 2, 0, 1, 0, 2, 0, 2, 1, 0, 2, 1 };

		// 0x10, 0x48 (x, y)
		public GPoint[] Array_36fa_10_48 = {
			new(250, 101), new(242, 96), new(253, 114), new(244, 109), new(241, 102),
			new(245, 123), new(232, 107), new(231, 114), new(234, 102), new(230, 115),
			new(240, 102), new(241, 120), new(226, 99), new(242, 101)};

		// 0x12, 0x4a (x1, y1)
		public GPoint[] Array_36fa_12_4a = {
			new(27, 6), new(13, 1), new(30, 15), new(23, 14), new(23, 16),
			new(25, 11), new(15, 9), new(13, 11), new(14, 10), new(16, 14),
			new(20, 14), new(27, 12), new(8, 11), new(21, 16)};

		// 0x80, 0xf0 (x, y)
		public GPoint[,] Array_36fa_80_f0 = {
			{ new(41, 125), new(104, 121), new(189, 124), new(277, 117) },
			{ new(44, 115), new(121, 121), new(203, 116), new(283, 118) },
			{ new(36, 126), new(119, 116), new(195, 115), new(275, 117) },
			{ new(37, 122), new(114, 119), new(196, 119), new(275, 112) },
			{ new(29, 118), new(119, 115), new(195, 123), new(275, 120) },
			{ new(36, 115), new(113, 117), new(202, 118), new(272, 115) },
			{ new(35, 117), new(111, 118), new(193, 118), new(282, 121) }};

		// 0x82, 0xf2 (x1, y1)
		public GPoint[,] Array_36fa_82_f2 = {
			{ new(169, 8), new(167, 34), new(174, 61), new(167, 85) },
			{ new(175, 9), new(178, 36), new(177, 63), new(176, 84) },
			{ new(170, 11), new(170, 33), new(171, 61), new(170, 86) },
			{ new(172, 8), new(172, 36), new(166, 63), new(168, 85) },
			{ new(166, 10), new(167, 35), new(174, 60), new(173, 87) },
			{ new(170, 9), new(174, 37), new(169, 62), new(170, 84) },
			{ new(176, 10), new(168, 33), new(168, 61), new(174, 84) }};

		public int Var_42 = 0; // ushort
		public int Var_44 = 0; // ushort
		public int Var_46 = 0; // ushort
		public int Var_48 = 0; // ushort
		public ushort Var_4a = 0; // ushort
		public int Var_4c = 0;  // ushort
		public int Var_4e = 0; // ushort
		public int Var_50 = 0; // ushort
		public int Var_52 = 0; // ushort
		public int Var_54 = 0; // ushort
		public ushort Var_56 = 0; // ushort
		public ushort Var_58 = 0; // byte
		public ushort Var_59 = 0; // byte
		public ushort Var_5a_TimerInitialized = 0; // byte
		public ushort Var_5c_TickCount = 0; // ushort
		public int Var_5e = 7; // byte

		public ushort Var_60 = 0; // ushort
		public ushort Var_62 = 0; // ushort
		public ushort Var_64 = 0; // ushort
		public ushort Var_66 = 0; // ushort
		public ushort Var_68 = 0; // ushort
		public ushort Var_6a = 0; // ushort
		public ushort Var_6c = 0; // ushort

		public CRectangle Var_aa_Screen0_Rectangle = new CRectangle(0, 0, 0, 319, 199, 0x1, 15, 0, 4, 0, 0);
		public CRectangle Var_19d4_Screen1_Rectangle = new CRectangle(1, 0, 0, 319, 199, 0x0, 15, 0, 4, 0, 0);
		public CRectangle Var_19e8_Screen2_Rectangle = new CRectangle(2, 0, 0, 319, 199, 0x0, 15, 0, 4, 0, 0);

		public byte[] Array_1946_PlayerColours = { 12, 15, 10, 9, 14, 11, 13, 7 };
		// for texts and lines: the same, but brighter for the dark colours of a big game
		public byte[] PlayerTextColours = { 12, 15, 10, 9, 14, 11, 13, 7 };
		// for the small squares on the maps
		public byte[] PlayerMapColours = { 12, 15, 10, 9, 14, 11, 13, 7 };
		public byte[] Array_1956 = { 4, 7, 2, 1, 10, 3, 4, 8 };
		public string[] Array_1966_GovernmentNames = { "Anarchy", "Despotism", "Monarchy", "Communist", "Republic", "Democratic" };

		public char Var_1a30_SoundDriverType = 'N';
		public int Var_1a3e = 0;
		public int Var_1ae0 = 0;

		public string[] Array_19b2_GovernmentTypeNames = ["Mr.", "Emperor", "King", "Comrade", "President", "President"];

		// Convert pixel value to actual TerrainTypeEnum value
		public TerrainTypeEnum[] PixelValuesToTerrainTypes = {
			TerrainTypeEnum.Invalid,	// Undefined0 = 0
			TerrainTypeEnum.Water,		// Water = 1
			TerrainTypeEnum.Forest,		// Forest = 2
			TerrainTypeEnum.Swamp,		// Swamp = 3
			TerrainTypeEnum.Invalid,	// Undefined4 = 4
			TerrainTypeEnum.Invalid,	// Undefined5 = 5
			TerrainTypeEnum.Plains,		// Plains = 6
			TerrainTypeEnum.Tundra,		// Tundra = 7
			TerrainTypeEnum.Invalid,	// Undefined8 = 8
			TerrainTypeEnum.River,		// River = 9
			TerrainTypeEnum.Grassland,	// Grassland = 10
			TerrainTypeEnum.Jungle,		// Jungle = 11
			TerrainTypeEnum.Hills,		// Hills = 12
			TerrainTypeEnum.Mountains,	// Mountains = 13
			TerrainTypeEnum.Desert,		// Desert = 14
			TerrainTypeEnum.Arctic		// Arctic = 15
		};

		public int[] TerrainTypeToPixelValues = {
			14, // Desert = 0
			6, // Plains = 1
			10, // Grassland = 2
			2, // Forest = 3
			12, // Hills = 4
			13, // Mountains = 5
			7, // Tundra = 6
			15, // Arctic = 7
			3, // Swamp = 8
			11, // Jungle = 9
			1, // Water = 10
			9 // River = 11
		};

		public bool Var_2f98_PatternAvailable = false;

		public int Var_d7f2_MenuBoxCheckedOptions = 0;
		public int Var_b276_MenuBoxDisabledOptions = 0;
		public int Var_2f9a_MenuBoxDefaultOptionIndex = -1;
		public bool Var_2f9c_MenuBoxHelpRequested = false;

		/// <summary>
		/// Allows to customize dialog shown by F0_1238_001e_ShowDialog().
		/// </summary>
		public MenuBoxReportTypeEnum Var_2f9e_MessageBoxStyle = MenuBoxReportTypeEnum.None;
		public bool Var_2fa2_DialogMousePressed = false;
		public string[] Array_2fac = { "Defense Minister:", "Domestic Advisor:", "Foreign Minister:", "Science Advisor:" };

		// { "$US", "$THEM", "$BUCKS", "$RPLC1", "$RPLC2" }
		public string[] Array_30b8 = { "", "", "", "", "" };

		// the ruler's title at each difficulty level (Chief Caesar, Lord Caesar...), in the saved game lists and the Hall of Fame
		public string[] Array_33a2_RulerTitles = { "Chief", "Lord", "Prince", "King", "Emperor" };

		public int Var_3484 = -1;
		public GPoint[] Array_35da = { new(0, 0), new(36, 19), new(45, 22), new(38, 15), new(41, 24), new(12, 18), new(39, 18), new(57, 24), 
			new(0, 0), new(44, 12), new(42, 42), new(33, 16), new(5, 23), new(66, 19), new(31, 14), new(49, 19) };

		/// <summary>
		/// Earth start squares for the replacement Earth map (MAP.PIC from the custom art). That map is made from Natural Earth data
		/// in a projection fitted to the original map, so the starts are each tribe's historic capital, e.g. Rome, Berlin, Memphis,
		/// Washington, Tenochtitlan, much where the original puts them; Athens falls in the sea, so the Greeks start on land beside it,
		/// and the English (in Britain) and the French move a square so that every two tribes start at least 3 squares apart.
		/// </summary>
		public GPoint[] ReplacementEarthStarts = { new(0, 0), new(35, 18), new(45, 22), new(35, 13), new(41, 23), new(12, 19), new(38, 19), new(57, 24),
			new(0, 0), new(43, 12), new(41, 42), new(32, 16), new(5, 26), new(66, 19), new(30, 13), new(63, 16) };

		public int Var_3934 = -1;

		public int Var_3936 = -1;
		public int Var_3c62 = 0;

#region Mouse data
		// Currently pressed mouse button: 0 - nothing, 1 - left button, 2 - right button
		//public int Var_db3a_MouseButton = 0;
		// Current mouse position, in pixels. Position (0, 0) is the top-left corner
		//public int Var_db3c_MouseXPos = 0;
		//public int Var_db3e_MouseYPos = 0;

		public int Var_5876_MouseIcon = 0;
		public int Var_5878_MouseIconXOffset = 0;
		public int Var_587a_MouseIconYOffset = 0;

		public int Var_6e92_MouseIconHandle = 0;
#endregion

		public bool Var_28bc = false;

		// 0x652e - after this offset the default values are set to 0
		public int Var_6b32_SelectedGameType = 0;
		public byte[] Var_6b34 = new byte[48];
		public int Var_6b64 = 0;
		public int Var_6b90_CurrentPlayer = 0;
		public int Var_6b92 = 0;
		public int Var_6c98 = 0;
		public int[] Array_6e00 = new int[32];
		public int[] Array_6e96 = new int[9];
		
		public bool Var_70d8 = false;
		public int[] Var_70da_Arr = new int[4];
		public int Var_70e2_CityHappyCitizenCount = 0;
		public int Var_70e4_CityUnhappyCitizenCount = 0;
		public int Var_70e6 = 0;
		public int[] Array_7eec = new int[4];

		public int Var_7ef6_PlanetLandMass = 1;
		public int Var_7ef8_PlanetTemperature = 1;
		public int Var_7efa_PlanetClimate = 1;
		public int Var_7efc_PlanetAge = 1;

		public int Var_8078 = 0;
		public int Var_b1e8 = 0;
		
		public int[] Array_b27a = new int[8];
		public int[] Array_b29a = new int[8];
		public int Var_b880 = 0;
		public int Var_b882 = 0;
		public int Var_b884 = 0;
		public int[,] Array_b886 = new int[10, 16];
		public int Var_b2ba = 0;
		public int[,] Array_d21c = new int[3, 20];
		public int[,] Array_d294 = new int[8, 4];
		public int[] Array_d2d4 = new int[4];
		public int Var_d2de = 0;
		public int Var_d2e0 = 0;
		public int Var_d2f6 = 0;

#region Map coordinates
		/// <summary>
		/// The width of the game's screens: 320 as in the original, or 352 for the wide map view (see GlobalPreferences.WideMap)
		/// </summary>
		public static int ScreenWidth { get; set; } = 320;

		/// <summary>The squares across the map view: 15 as in the original, 17 in the wide map view</summary>
		public static int MapViewWidth => (ScreenWidth - 80) / 16;

		/// <summary>The map view's middle column, from its left (7 in the original)</summary>
		public static int MapViewMiddle => MapViewWidth / 2;

		/// <summary>X coordinate of the top left cell in map view</summary>
		public int Var_d4cc_MapViewX = 0;
		/// <summary>Y coordinate of the top left cell in map view</summary>
		public int Var_d75e_MapViewY = 0;

		public int Var_6ed6_MiniMapX = 0;
		public int Var_70ea_MiniMapY = 0;
#endregion

		public int[] Array_d4ce = new int[64 + (16 * 32)];
		public bool Var_d760_HumanPlayerMessageFlag = false;
		public bool Var_d76a_EarthMap = false;
		public int Var_d804 = 0;
		public int Var_deba = 0;

		public int Var_db38 = 0;

		public int Var_db42 = 0;
		public int Var_dc48_GameEndType = 0;
		public int Var_dcfc = 0;
		public int Var_deb8 = 0;
		public int Var_df0c = 0;
		public int Var_df60 = 0;
		public int[] Array_df62 = new int[3];
		public int Var_e17a = 0;
		public int Var_e3c2 = 0;
		public int Var_e3c6 = 0;
		public int Var_e8b8 = 0;
		#endregion
	}
}
