using System.Collections.Generic;

// The messages between a game and a bot in the human player's seat: OpenCiv2's bot protocol, version 2 (its docs/BOTS.md),
// so that one bot can play both games. Nothing here knows the game itself. As JSON the names are in snake_case.
namespace OpenCiv1.Bots.Protocol
{
	/// <summary>The rules of the game, sent once before anything else. "Requires" is an advance, -1 for none.</summary>
	public class Hello
	{
		public string Type { get; } = "hello";
		public int Version { get; } = 2;
		public string Game { get; set; } = "";
		public int Civ { get; set; }
		public MapSize Map { get; set; } = new();

		/// <summary>The steps to the eight neighbours of a square, as [dx, dy]</summary>
		public int[][] Directions { get; set; } = [];

		/// <summary>A city's 21 squares as [dx, dy], in the order of the bits of City.Worked</summary>
		public int[][] CitySquares { get; set; } = [];
		public int MoveFragments { get; set; }
		public UnitType[] UnitTypes { get; set; } = [];
		public Improvement[] Improvements { get; set; } = [];
		public Advance[] Advances { get; set; } = [];
		public TerrainKind[] Terrain { get; set; } = [];
		public string[] Governments { get; set; } = [];
	}

	public class MapSize
	{
		public int Width { get; set; }
		public int Height { get; set; }
		public bool Flat { get; set; }
	}

	public class UnitType
	{
		public int Id { get; set; }
		public string Name { get; set; } = "";
		public int Attack { get; set; }
		public int Defense { get; set; }
		public int Move { get; set; }
		public int Hp { get; set; }
		public int Firepower { get; set; }
		public int Cost { get; set; }
		public int Hold { get; set; }

		/// <summary>0 land, 1 air, 2 sea</summary>
		public int Domain { get; set; }

		/// <summary>0 attack, 1 defense, 2 sea attack, 3 air attack, 4 sea transport, 5 settlers, 6 diplomacy, 7 trade</summary>
		public int Role { get; set; }
		public int Requires { get; set; }
		public int ObsoleteBy { get; set; }
	}

	public class Improvement
	{
		public int Id { get; set; }
		public string Name { get; set; } = "";
		public int Cost { get; set; }
		public int Upkeep { get; set; }
		public int Requires { get; set; }
		public bool Wonder { get; set; }
	}

	public class Advance
	{
		public int Id { get; set; }
		public string Name { get; set; } = "";
		public int[] Requires { get; set; } = [];
	}

	public class TerrainKind
	{
		/// <summary>10 is the ocean</summary>
		public int Id { get; set; }
		public string Name { get; set; } = "";
		public int MoveCost { get; set; }
		public int Defense { get; set; }
		public int Food { get; set; }
		public int Shields { get; set; }
		public int Trade { get; set; }
	}

	/// <summary>What the bot's civilization knows, at the start of its turn or when it asks.</summary>
	public class Turn
	{
		public string Type { get; set; } = "turn";

		// (the property has the name of its class, which "Turn.Turn" may not)
		[System.Text.Json.Serialization.JsonPropertyName("turn")]
		public int Number { get; set; }
		public int Year { get; set; }
		public Civ Civ { get; set; } = new();
		public List<Other> Others { get; set; } = [];
		public List<UnitState> Units { get; set; } = [];
		public List<CityState> Cities { get; set; } = [];
		public List<SeenUnit> SeenUnits { get; set; } = [];
		public List<SeenCity> SeenCities { get; set; } = [];
		public List<WonderState> Wonders { get; set; } = [];

		/// <summary>The squares seen: [x, y, terrain, special, river, improvements, hut]</summary>
		public List<int[]> Squares { get; set; } = [];
	}

	/// <summary>The bits of a square's improvements.</summary>
	public static class SquareFlags
	{
		public const int Units = 1, City = 2, Irrigation = 4, Mine = 8, Road = 0x10, Railroad = 0x20, Fortress = 0x40, Pollution = 0x80;
	}

	public class Civ
	{
		public int Gold { get; set; }
		public int Tax { get; set; }
		public int Science { get; set; }
		public int Luxury { get; set; }
		public int MaxRate { get; set; }
		public int Government { get; set; }

		/// <summary>The advance researched, or -1</summary>
		public int Researching { get; set; }
		public int ResearchProgress { get; set; }
		public int ResearchCost { get; set; }
		public int[] Advances { get; set; } = [];
		public Spaceship Spaceship { get; set; } = new();
	}

	public class Spaceship
	{
		public bool Exists { get; set; }
		public bool Launched { get; set; }
		public int ArrivalYear { get; set; }

		/// <summary>Structurals, the two components (propulsion, fuel) and the three modules (habitation, life support, solar)</summary>
		public int[] Parts { get; set; } = [];

		/// <summary>The chance to arrive in percent, as it is now (Civ1 only)</summary>
		public int Chance { get; set; }
	}

	public class Other
	{
		public int Civ { get; set; }
		public string Name { get; set; } = "";
		public bool War { get; set; }
		public bool Peace { get; set; }
		public bool Embassy { get; set; }
	}

	public class UnitState
	{
		/// <summary>The number used in actions</summary>
		public int Index { get; set; }
		public int Id { get; set; }
		public int Type { get; set; }
		public int X { get; set; }
		public int Y { get; set; }
		public int MovesLeft { get; set; }
		public int Hp { get; set; }
		public bool Veteran { get; set; }

		/// <summary>-1 none, 1 fortifying, 2 fortified, 3 sentry, 4 to 10 terrain work, 11 Go To</summary>
		public int Orders { get; set; }
		public int HomeCity { get; set; }

		/// <summary>Where Go To leads, as [x, y], or null</summary>
		public int[]? Goto { get; set; }
	}

	/// <summary>What a city can build or builds: a unit type or an improvement (wonders among them), the other null.</summary>
	public class Building
	{
		public int? UnitType { get; set; }
		public int? Improvement { get; set; }
	}

	public class CanBuild
	{
		public int[] Units { get; set; } = [];
		public int[] Improvements { get; set; } = [];
	}

	public class CityState
	{
		public int Index { get; set; }
		public int Id { get; set; }
		public string Name { get; set; } = "";
		public int X { get; set; }
		public int Y { get; set; }
		public int Size { get; set; }
		public int FoodBox { get; set; }
		public int ShieldBox { get; set; }
		public Building Building { get; set; } = new();

		/// <summary>Food and shields a turn left over, trade in all</summary>
		public int Food { get; set; }
		public int Shields { get; set; }
		public int Trade { get; set; }
		public int Science { get; set; }
		public int Tax { get; set; }
		public int Happy { get; set; }
		public int Unhappy { get; set; }
		public bool Disorder { get; set; }

		/// <summary>The squares worked, a bit for each of Hello.CitySquares</summary>
		public uint Worked { get; set; }
		public int Specialists { get; set; }
		public int[] Improvements { get; set; } = [];
		public CanBuild CanBuild { get; set; } = new();

		/// <summary>What each of Hello.CitySquares gives as [food, shields, trade], null for one that cannot be worked (Civ1 only)</summary>
		public int[]?[]? Yields { get; set; }

		/// <summary>The price of finishing what is built (Civ1 only)</summary>
		public int BuyCost { get; set; }

		/// <summary>On the coast, so that it can build ships (Civ1 only)</summary>
		public bool Coastal { get; set; }
	}

	public class SeenUnit
	{
		public int Owner { get; set; }
		public int Type { get; set; }
		public int X { get; set; }
		public int Y { get; set; }
	}

	public class SeenCity
	{
		public int Owner { get; set; }
		public string Name { get; set; } = "";
		public int X { get; set; }
		public int Y { get; set; }
		public int Size { get; set; }
	}

	public class WonderState
	{
		public int Improvement { get; set; }
		public int Owner { get; set; }
	}

	/// <summary>What a bot does. Which of the rest are needed depends on the action (docs/BOTS.md in OpenCiv2).</summary>
	public class BotAction
	{
		public string Action { get; set; } = "";
		public int Unit { get; set; } = -1;
		public int City { get; set; } = -1;
		public int[]? To { get; set; }
		public int? UnitType { get; set; }
		public int? Improvement { get; set; }
		public int Square { get; set; }
		public bool Work { get; set; }
		public int Index { get; set; }

		/// <summary>For arrange: the squares to work, as in CityState.Worked</summary>
		public uint? Squares { get; set; }
		public int Kind { get; set; }
		public int Tax { get; set; }
		public int Science { get; set; }
		public int Advance { get; set; } = -1;
	}

	public class Result
	{
		public string Type { get; } = "result";
		public string Action { get; set; } = "";
		public bool Ok { get; set; }
		public string? Error { get; set; }

		/// <summary>The unit after its action, or null if it is gone</summary>
		public UnitState? Unit { get; set; }
		public CityState? City { get; set; }
		public Civ? Civ { get; set; }
		public List<Message> Messages { get; set; } = [];

		/// <summary>The squares seen within 2 of the unit</summary>
		public List<int[]>? Squares { get; set; }
		public List<SeenUnit>? SeenUnits { get; set; }
	}

	public class Message
	{
		public string Type { get; } = "message";
		public string Title { get; set; } = "";
		public string[] Text { get; set; } = [];
	}

	/// <summary>The game asks, and waits for the id of an option.</summary>
	public class Question
	{
		public string Type { get; } = "question";
		public string Title { get; set; } = "";
		public string[] Text { get; set; } = [];
		public string Section { get; set; } = "";

		/// <summary>What is asked: peace, exchange_advances, tribute, research, government ... or null</summary>
		public string? Ask { get; set; }
		public string Kind { get; } = "choose";
		public List<Option> Options { get; set; } = [];
		public int Default { get; set; }
		public string[] Buttons { get; } = ["ok"];
		public int? Civ { get; set; }
		public int? Gold { get; set; }
		public int? Advance { get; set; }
		public int? ForAdvance { get; set; }
		public int? Chance { get; set; }

		/// <summary>The id of the option with that role, or the default's</summary>
		public int WithRole(string role) => Options.Find(o => o.Role == role)?.Id ?? Default;
	}

	public class Option
	{
		public int Id { get; set; }
		public string Text { get; set; } = "";
		public bool Disabled { get; set; }
		public bool Checked { get; set; }
		public string? Role { get; set; }
		public int? Advance { get; set; }
		public int? Government { get; set; }
	}

	public class GameOver
	{
		public string Type { get; } = "game_over";

		/// <summary>conquest, spaceship, defeat, lost (another's spaceship) or retired</summary>
		public string Reason { get; set; } = "";
		public bool Won { get; set; }
		public int Score { get; set; }
		public int Turn { get; set; }
		public int Year { get; set; }
	}

	/// <summary>The game as a bot in the human's seat reaches it, in its turn.</summary>
	public interface IGameLink
	{
		Hello Hello { get; }

		/// <summary>The state now</summary>
		Turn State();
		Result Act(BotAction action);
	}

	/// <summary>A bot that plays the human player's civilization.</summary>
	public interface ISeatBot
	{
		string Name { get; }

		/// <summary>Plays a turn: the turn ends when the method returns.</summary>
		void PlayTurn(IGameLink game, Turn turn);

		/// <summary>Answers a question with the id of an option.</summary>
		int Answer(Question question);

		void Tell(Message message)
		{
		}

		void Over(GameOver over)
		{
		}
	}
}
