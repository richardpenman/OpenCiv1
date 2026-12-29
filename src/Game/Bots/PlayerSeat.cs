using OpenCiv1.Bots.Protocol;
using OpenCiv1.Graphics;
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenCiv1.Bots
{
	/// <summary>
	/// The human player's seat with a bot in it. The game treats the bot's civilization as the human's, at the chosen difficulty:
	/// its prices, its unhappy citizens, its research, and the other leaders' talks. The bot sees what the player would, and its
	/// orders are the player's own commands.
	/// </summary>
	public class PlayerSeat : IGameLink
	{
		private readonly OpenCiv1Game game;
		private readonly ISeatBot bot;
		private readonly List<Message> messages = new();
		private bool inAction = false;
		private Hello? hello;

		public PlayerSeat(OpenCiv1Game game, ISeatBot bot)
		{
			this.game = game;
			this.bot = bot;
		}

		public ISeatBot Bot => this.bot;

		/// <summary>What a city can build, as the game last listed it (see GameEngine.F0_1ade_0421_SelectCityProduction)</summary>
		public int[] BuildOptions { get; set; } = [];

		/// <summary>The game only lists what the city can build, and chooses nothing</summary>
		public bool ListingOptions { get; private set; }

		private int PlayerID => Data.HumanPlayerID;
		private GameData Data => this.game.GameData;
		private Player Me => Data.Players[PlayerID];
		private int Bit => 1 << PlayerID;

		#region The turn

		/// <summary>The player's turn: standing orders, the bot's actions, then the end of turn for all units.</summary>
		public void PlayTurn()
		{
			for (int i = 0; i < 128 && Going; i++)
				StartUnit(i);

			if (!Going)
				return;

			this.bot.PlayTurn(this, State("turn"));

			for (int i = 0; i < 128 && Going; i++)
			{
				Unit unit = Me.Units[i];

				if (unit.UnitType != UnitTypeEnum.None && unit.RemainingMoves > 0 &&
					(unit.Status & (UnitStatusEnum.Sentry | UnitStatusEnum.Fortified | UnitStatusEnum.Fortifying)) == UnitStatusEnum.None)
				{
					Command(i, ' ');
				}
			}
		}

		private bool Going => this.game.Var_dc48_GameEndType == 0;

		private void StartUnit(int id)
		{
			Unit unit = Me.Units[id];

			if (unit.UnitType == UnitTypeEnum.None)
				return;

			this.game.UnitManagement.F0_1866_01dc_UpdateUnitVisibility(unit.Position.X, unit.Position.Y, PlayerID, id, false);

			if (unit.Status.HasFlag(UnitStatusEnum.Fortifying))
			{
				unit.ClearStatusFlags(UnitStatusEnum.Fortifying);
				unit.Status |= UnitStatusEnum.Fortified;
				return;
			}

			if ((unit.Status & (UnitStatusEnum.Sentry | UnitStatusEnum.Fortified)) != UnitStatusEnum.None)
				return;

			if (unit.GoToDestination.X != -1)
			{
				FollowGoTo(id);
			}
			else if ((unit.Status & UnitStatusEnum.SettlerBuildFortress) != UnitStatusEnum.None && unit.UnitType == UnitTypeEnum.Settler)
			{
				Command(id, (unit.Status & UnitStatusEnum.SettlerBuildFortress) switch
				{
					UnitStatusEnum.SettlerBuildFortress => 'f',
					UnitStatusEnum.SettlerBuildIrrigation => 'i',
					_ => unit.Status.HasFlag(UnitStatusEnum.SettlerBuildRoadOrRail) ? 'p' : 'm'
				});
			}
			else if (unit.Status.HasFlag(UnitStatusEnum.SettlerBuildRoadOrRail) && unit.UnitType == UnitTypeEnum.Settler)
			{
				Command(id, 'r');
			}
		}

		private void FollowGoTo(int id)
		{
			Unit unit = Me.Units[id];

			for (int i = 0; i < 30 && Going && unit.UnitType != UnitTypeEnum.None && unit.GoToDestination.X != -1 && unit.RemainingMoves > 0; i++)
			{
				(GPoint at, int moves) = (unit.Position, unit.RemainingMoves);
				Command(id, '\0');

				if (unit.Position == at && unit.RemainingMoves == moves)
					break;
			}
		}

		private void Command(int unitID, int command) => this.game.PlayerTurn.RunCommand(unitID, command);

		public void Over(GameOver over) => this.bot.Over(over);

		#endregion

		#region Actions

		public Result Act(BotAction action)
		{
			Result result = new() { Action = action.Action };
			this.messages.Clear();
			this.inAction = true;
			(int X, int Y)? around = null;

			try
			{
				if (action.Unit >= 0)
				{
					if (action.Unit >= 128 || Me.Units[action.Unit].UnitType == UnitTypeEnum.None)
						throw new InvalidOperationException("no such unit");

					Unit unit = Me.Units[action.Unit];
					around = (unit.Position.X, unit.Position.Y);
					ActWithUnit(unit, action);
				}
				else if (action.City >= 0)
				{
					if (action.City >= Data.Cities.Length || Data.Cities[action.City].Status == CityStatusEnum.Invalid || Data.Cities[action.City].PlayerID != PlayerID)
						throw new InvalidOperationException("no such city");

					ActWithCity(Data.Cities[action.City], action);
				}
				else
				{
					ActForCiv(action);
				}

				result.Ok = true;
			}
			catch (InvalidOperationException e)
			{
				result.Error = e.Message;
			}
			finally
			{
				this.inAction = false;
			}

			if (action.Unit >= 0 && action.Unit < 128)
			{
				Unit unit = Me.Units[action.Unit];

				if (unit.UnitType != UnitTypeEnum.None)
				{
					NoteUnits();
					result.Unit = Describe(unit);
					around = (unit.Position.X, unit.Position.Y);
				}

				if (around is (int X, int Y) at)
				{
					result.Squares = new();

					for (int dy = -2; dy <= 2; dy++)
						for (int dx = -2; dx <= 2; dx++)
							AddSquare(result.Squares, GameView.WrapX(at.X + dx), at.Y + dy);
				}
			}
			else if (action.City >= 0 && action.City < Data.Cities.Length && Data.Cities[action.City].PlayerID == PlayerID)
			{
				result.City = Describe(Data.Cities[action.City]);
			}

			result.Civ = DescribeCiv();
			result.SeenUnits = SeenUnits();
			result.Messages.AddRange(this.messages);
			this.messages.Clear();
			return result;
		}

		private void ActWithUnit(Unit unit, BotAction action)
		{
			int id = action.Unit;
			UnitDefinition type = Data.Units[(int)unit.UnitType];

			if (action.Action != "goto")
			{
				unit.GoToDestination = OpenCiv1Game.InvalidPosition;
				unit.GoToNextDirection = -1;
			}

			switch (action.Action)
			{
				case "move":
				{
					int direction = DirectionTo(unit, action.To);
					Ready(unit);
					(GPoint at, int moves, int units) = (unit.Position, unit.RemainingMoves, Me.Units.Count(u => u.UnitType != UnitTypeEnum.None));
					Command(id, direction);

					if (unit.UnitType != UnitTypeEnum.None && unit.Position == at && unit.RemainingMoves == moves &&
						units == Me.Units.Count(u => u.UnitType != UnitTypeEnum.None))
					{
						throw new InvalidOperationException("the move was not made");
					}
					break;
				}

				case "goto":
					if (action.To is not [int x, int y] || !GameView.OnMap(y))
						throw new InvalidOperationException("goto needs to: [x, y]");

					Wake(unit);
					unit.GoToDestination = new GPoint(GameView.WrapX(x), y);
					unit.GoToNextDirection = -1;
					FollowGoTo(id);

					if (unit.UnitType != UnitTypeEnum.None && unit.GoToDestination.X == -1 && !(unit.Position.X == GameView.WrapX(x) && unit.Position.Y == y))
						throw new InvalidOperationException("no way there");
					break;

				case "found_city":
					Settler(unit);
					Ready(unit);
					Command(id, 'b');

					if (unit.UnitType != UnitTypeEnum.None)
						throw new InvalidOperationException("no city can be founded here");
					break;

				case "road": Work(unit, 'r'); break;
				case "irrigation": Work(unit, 'i'); break;
				case "mine": Work(unit, 'm'); break;
				case "pollution": Work(unit, 'p'); break;
				case "fortress": Work(unit, 'f'); break;

				case "fortify":
					if (unit.UnitType == UnitTypeEnum.Settler || type.MovementType != UnitMovementTypeEnum.Land)
						throw new InvalidOperationException("this unit cannot fortify");

					if (!unit.Status.HasFlag(UnitStatusEnum.Fortified))
						Command(id, 'f');
					break;

				case "sentry": Command(id, 's'); break;
				case "disband": Command(id, 'D'); break;
				case "home_city": Command(id, 'h'); break;
				case "pillage": Ready(unit); Command(id, 'P'); break;
				case "unload": Command(id, 'u'); break;
				case "wake": Wake(unit); break;
				default: throw new InvalidOperationException($"unknown action {action.Action}");
			}
		}

		private static void Wake(Unit unit) =>
			unit.ClearStatusFlags(UnitStatusEnum.Sentry | UnitStatusEnum.Fortifying | UnitStatusEnum.Fortified | UnitStatusEnum.SettlerBuildRoadOrRail |
				UnitStatusEnum.SettlerBuildFortress);

		private static void Ready(Unit unit)
		{
			if (unit.RemainingMoves <= 0)
				throw new InvalidOperationException("the unit has no moves left");

			Wake(unit);
		}

		private static void Settler(Unit unit)
		{
			if (unit.UnitType != UnitTypeEnum.Settler)
				throw new InvalidOperationException("only Settlers can do this");
		}

		private void Work(Unit unit, char command)
		{
			Settler(unit);
			Ready(unit);
			unit.SpecialMoves = 0;
			GPoint at = unit.Position;
			var before = this.game.MapManagement.F0_2aea_1585_GetVisibleTerrainImprovements(at.X, at.Y);
			Command(unit.ID, command);

			if (unit.RemainingMoves > 0 && before == this.game.MapManagement.F0_2aea_1585_GetVisibleTerrainImprovements(at.X, at.Y))
				throw new InvalidOperationException("this work cannot be done here");
		}

		private int DirectionTo(Unit unit, int[]? to)
		{
			if (to is [int x, int y])
			{
				for (int i = 1; i < 9; i++)
				{
					if (GameView.WrapX(unit.Position.X + this.game.MoveDirections[i].X) == GameView.WrapX(x) && unit.Position.Y + this.game.MoveDirections[i].Y == y)
						return i;
				}
			}

			throw new InvalidOperationException("move needs to: [x, y], a square next to the unit");
		}

		private void ActWithCity(City city, BotAction action)
		{
			switch (action.Action)
			{
				case "build":
				{
					int choice = action.UnitType ?? -(action.Improvement ?? 0);

					if (!Options(city).Contains(choice) || (action.UnitType == null && action.Improvement == null))
						throw new InvalidOperationException("the city cannot build this");

					Produce(city, choice);
					break;
				}

				case "buy":
				{
					int price = BuyCost(city);

					if (city.Status.HasFlag(CityStatusEnum.CivilDisorder))
						throw new InvalidOperationException("the city is in disorder");

					if (price > Me.Coins)
						throw new InvalidOperationException("not enough gold");

					city.ShieldsCount = (short)Math.Max(city.ShieldsCount, 10 * CostOf(city.CurrentProductionID));
					Me.Coins -= (short)price;
					break;
				}

				// as the city window's list of improvements: one a turn, for a coin a shield (Civ1 only)
				case "sell":
				{
					if (action.Improvement is not (>= 1 and <= 21) || !city.HasImprovement((ImprovementEnum)action.Improvement.Value))
						throw new InvalidOperationException("the city does not have this");

					if (city.Status.HasFlag(CityStatusEnum.ImprovementSoldThisTurn))
						throw new InvalidOperationException("one improvement a turn");

					Me.Coins += (short)(10 * Data.GetImprovementType(action.Improvement.Value).Cost);
					city.RemoveImprovement((ImprovementEnum)action.Improvement.Value);
					city.Status |= CityStatusEnum.ImprovementSoldThisTurn;
					break;
				}

				case "work":
				{
					int free = (int)(city.WorkerFlags >>> 26);
					uint bit = 1u << action.Square;

					if (action.Square < 0 || action.Square > 19 || ((city.WorkerFlags & bit) != 0) == action.Work)
						throw new InvalidOperationException("no change");

					if (action.Work && free == 0)
						throw new InvalidOperationException("no specialist free");

					uint before = city.WorkerFlags;
					uint squares = (before & 0x3ffffff) ^ bit;
					city.WorkerFlags = squares | ((uint)(free + (action.Work ? -1 : 1)) << 26);
					this.game.CityWorker.F0_1d12_0045_ProcessCityState(city.ID, -1);

					if (action.Work && (city.WorkerFlags & bit) == 0)
					{
						city.WorkerFlags = before;
						throw new InvalidOperationException("the square cannot be worked");
					}
					break;
				}

				// all citizens placed again, "index" of them as entertainers and the rest on "squares", or where the game chooses (Civ1 only)
				case "arrange":
					city.WorkerFlags = (uint)Math.Clamp(action.Index, 0, city.ActualSize) << 26 | (action.Squares is uint chosen ? chosen & 0xfffff | 0x100000 : 0);
					this.game.CityWorker.F0_1d12_0045_ProcessCityState(city.ID, -1);
					break;

				default: throw new InvalidOperationException($"unknown action {action.Action}");
			}
		}

		private void Produce(City city, int choice)
		{
			if (city.CurrentProductionID >= 0)
				Me.UnitsInProduction[city.CurrentProductionID]--;

			city.CurrentProductionID = (sbyte)choice;

			if (choice >= 0)
				Me.UnitsInProduction[choice]++;
		}

		private int CostOf(int production) => production >= 0 ? Data.Units[production].Cost : Data.GetImprovementType(-production).Cost;

		/// <summary>As the city window's Buy (CityWorker)</summary>
		private int BuyCost(City city)
		{
			int missing = Math.Clamp(10 * CostOf(city.CurrentProductionID) - city.ShieldsCount, 0, 999);
			int price = city.CurrentProductionID >= 0 ? missing * missing / 20 + missing * 2 : missing * (city.CurrentProductionID < -21 ? 4 : 2);

			return city.ShieldsCount == 0 ? price * 2 : price;
		}

		private int[] Options(City city)
		{
			ListingOptions = true;
			BuildOptions = [];

			try
			{
				this.game.GameEngine.F0_1ade_0421_SelectCityProduction(PlayerID, city.ID);
			}
			finally
			{
				ListingOptions = false;
			}

			return BuildOptions;
		}

		private void ActForCiv(BotAction action)
		{
			switch (action.Action)
			{
				case "rates":
					if (action.Tax < 0 || action.Science < 0 || action.Tax + action.Science > 10)
						throw new InvalidOperationException("the rates are tenths, ten together at most");

					Me.TaxRate = (short)action.Tax;
					Me.ScienceTaxRate = (short)action.Science;
					break;

				case "research":
					if (Me.ResearchTechnologyID != -1 && Me.ResearchProgress != 0)
						throw new InvalidOperationException("something is researched already");

					if (!CanResearch(action.Advance))
						throw new InvalidOperationException("this cannot be researched yet");

					Me.ResearchTechnologyID = (short)action.Advance;
					break;

				case "revolution":
					if (Me.GovernmentType == GovernmentTypeEnum.Anarchy)
						throw new InvalidOperationException("a revolution is under way");

					Me.GovernmentType = GovernmentTypeEnum.Anarchy;
					break;

				case "spaceship":
					if ((Data.SpaceshipFlags & GameData.ShipLaunched(PlayerID)) != 0 || !HasShip(PlayerID) || ShipParts().Skip(1).Any(p => p == 0))
						throw new InvalidOperationException("there is no spaceship to launch");

					if (Ask(new Question { Ask = "launch", Section = "LAUNCH", Chance = Me.SpaceshipSuccessRate }, "cancel", "launch") == 1)
						this.game.Spaceship.F18_0000_15c3_LaunchSpaceshipDialog(PlayerID);
					break;

				case "state":
				case "end_turn":
					break;

				default: throw new InvalidOperationException($"unknown action {action.Action}");
			}
		}

		private bool CanResearch(int advance) => advance >= 0 && advance < 72 && !Has(advance) &&
			Has((int)Data.TechnologyAdvances[advance].RequiresTechnologyAdvance1) && Has((int)Data.TechnologyAdvances[advance].RequiresTechnologyAdvance2);

		private bool Has(int advance) => this.game.GameEngine.F0_1ade_22b5_PlayerHasTechnology(PlayerID, (TechnologyAdvanceEnum)advance);

		private bool HasShip(int playerID) => (Data.SpaceshipFlags & GameData.ShipBuilt(playerID)) != 0;

		#endregion

		#region Questions and messages

		/// <summary>The other leader the bot talks with, or last talked with</summary>
		private int talkingTo = -1;

		// the questions of the talks and of a few other dialogs, by the name of their text in the original's KING.TXT: what is
		// asked and the options' roles, in the game's order
		private static readonly Dictionary<string, (string Ask, string[] Roles)> kingQuestions = new()
		{
			["*EXCHANGE"] = ("exchange_advances", ["refuse", "accept"]),
			["*CANCEL"] = ("cancel_treaty", ["refuse", "accept"]),
			["*TRIBUTE"] = ("tribute", ["refuse", "pay"]),
			["*TAKECIV"] = ("demand_advance", ["refuse", "give"]),
			["*PEACE"] = ("peace", ["refuse", "accept"]),
			["*GIVECIV"] = ("ceasefire_for_advance", ["refuse", "accept"]),
			["*GIVECASH"] = ("peace_for_gold", ["refuse", "accept"]),
			["*GROVEL"] = ("surrender", ["refuse", "accept"]),
			["*THREAT"] = ("diplomacy_menu", ["farewell", "ask_war", "demand_tribute"]),
			["*MERCENARY"] = ("war_for_gold", ["refuse", "pay"]),
			["*REV"] = ("revolution", ["no", "yes"])
		};

		// the options of the game's other menus that have a role
		private static readonly Dictionary<string, (string Ask, string Role)> menuOptions = new()
		{
			["Break treaty."] = ("break_peace", "break"),
			["Cancel action."] = ("break_peace", "cancel"),
			["Attack"] = ("weak_attack", "attack"),
			["Cancel"] = ("weak_attack", "cancel"),
			["Cancel action"] = ("bribe", "cancel"),
			["Bribe unit"] = ("bribe", "bribe"),
			["Propulsion"] = ("spaceship_component", "propulsion"),
			["Fuel"] = ("spaceship_component", "fuel"),
			["Habitation"] = ("spaceship_module", "habitation"),
			["Life Support"] = ("spaceship_module", "life_support"),
			["Solar Panel"] = ("spaceship_module", "solar"),
			["Keep moving"] = ("caravan", "keep_moving"),
			["Establish trade route"] = ("caravan", "trade_route"),
			["Help build WONDER."] = ("caravan", "help_wonder"),
			["Establish Embassy"] = ("diplomat_action", "embassy"),
			["Investigate City"] = ("diplomat_action", "investigate"),
			["Steal Technology"] = ("diplomat_action", "steal"),
			["Industrial Sabotage"] = ("diplomat_action", "sabotage"),
			["Incite a Revolt"] = ("diplomat_action", "incite"),
			["Meet with King"] = ("diplomat_action", "meet"),
			["Forget it"] = ("incite", "cancel"),
			["Incite revolt"] = ("incite", "incite")
		};

		private int Ask(Question question, params string[] roles)
		{
			for (int i = 0; i < roles.Length; i++)
				question.Options.Add(new Option { Id = i, Role = roles[i], Text = roles[i] });

			return Check(question);
		}

		private int Check(Question question)
		{
			int answer = this.bot.Answer(question);

			return question.Options.Exists(o => o.Id == answer && !o.Disabled) ? answer : question.Default;
		}

		/// <summary>Another leader wishes to talk (ask), or the bot's Diplomat has brought the two together.</summary>
		/// <returns>Whether they talk</returns>
		public bool MeetLeader(int playerID, bool ask)
		{
			this.talkingTo = playerID;

			return !ask || Ask(new Question { Ask = "audience", Section = "EMISSARY", Civ = playerID }, "grant", "dismiss") == 0;
		}

		/// <summary>
		/// A dialog of the game: a question if it has options (the lines that begin with a space), else a message.
		/// </summary>
		/// <returns>The option chosen, from 0</returns>
		public int Dialog(string text)
		{
			string[] lines = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
			string[] options = lines.Where(l => l.StartsWith(' ') && l.Trim().Length > 0).Select(l => l.Trim()).ToArray();
			Question question = new() { Text = lines.Where(l => !l.StartsWith(' ')).ToArray() };
			int disabled = this.game.Var_b276_MenuBoxDisabledOptions;
			this.game.Var_b276_MenuBoxDisabledOptions = 0;

			if (lines.Length == 1 && kingQuestions.TryGetValue(lines[0], out var king))
			{
				question.Section = lines[0][1..];
				question.Ask = king.Ask;
				question.Civ = this.talkingTo;
				question.Advance = FindAdvance(this.game.Array_30b8[3]);

				if (int.TryParse(this.game.Array_30b8[2], out int gold))
					question.Gold = gold;

				for (int i = 0; i < king.Roles.Length; i++)
					question.Options.Add(new Option { Id = i, Role = king.Roles[i], Text = king.Roles[i] });
			}
			else if (options.Length < 1)
			{
				Message message = new() { Text = question.Text };

				if (this.inAction)
					this.messages.Add(message);
				else
					this.bot.Tell(message);

				return 0;
			}
			else
			{
				for (int i = 0; i < options.Length; i++)
				{
					Option option = new() { Id = i, Text = options[i] };

					if (menuOptions.TryGetValue(options[i], out var known))
						(question.Ask, option.Role) = known;
					else if (options[i].StartsWith("Subvert city"))
						(question.Ask, option.Role) = ("incite", "subvert");
					else if (FindAdvance(options[i]) is int advance)
						(question.Ask, option.Advance) = ("take_advance", advance);

					question.Options.Add(option);
				}
			}

			// a price in the text: "will revolt for 300 coins"
			if (question.Gold == null && question.Ask is "incite" or "bribe" && string.Join(' ', question.Text).Split(' ') is string[] words &&
				Array.IndexOf(words, "for") is int at && at >= 0 && at + 1 < words.Length && int.TryParse(words[at + 1], out int price))
			{
				question.Gold = price;
			}

			foreach (Option option in question.Options)
				option.Disabled = (disabled & (1 << option.Id)) != 0;

			question.Default = question.Options.Find(o => !o.Disabled)?.Id ?? 0;
			return Check(question);
		}

		private int? FindAdvance(string name)
		{
			int advance = Array.FindIndex(Data.TechnologyAdvances, 0, 72, a => a.Name == name);

			return advance >= 0 && name.Length > 0 ? advance : null;
		}

		/// <summary>What to research next (the game's list, which leaves some out).</summary>
		public int ChooseResearch(int[] advances)
		{
			Question question = new() { Ask = "research", Section = "RESEARCH" };

			for (int i = 0; i < advances.Length; i++)
				question.Options.Add(new Option { Id = i, Advance = advances[i], Text = Data.TechnologyAdvances[advances[i]].Name });

			return Check(question);
		}

		public GovernmentTypeEnum ChooseGovernment()
		{
			bool any = this.game.CityWorker.F0_1d12_6c97_PlayerHasWonder(PlayerID, WonderEnum.Pyramids);
			Question question = new() { Ask = "government", Section = "PICKGOVT" };

			void Add(GovernmentTypeEnum government, TechnologyAdvanceEnum needs)
			{
				if (any || needs == TechnologyAdvanceEnum.None || Has((int)needs))
				{
					question.Options.Add(new Option { Id = question.Options.Count, Government = (int)government,
						Text = this.game.Array_1966_GovernmentNames[(int)government] });
				}
			}

			Add(GovernmentTypeEnum.Despotism, TechnologyAdvanceEnum.None);
			Add(GovernmentTypeEnum.Monarchy, TechnologyAdvanceEnum.Monarchy);
			Add(GovernmentTypeEnum.Communist, TechnologyAdvanceEnum.Communism);
			Add(GovernmentTypeEnum.Republic, TechnologyAdvanceEnum.TheRepublic);
			Add(GovernmentTypeEnum.Democracy, TechnologyAdvanceEnum.Democracy);

			return (GovernmentTypeEnum)question.Options[Check(question)].Government!.Value;
		}

		#endregion

		#region State

		private IEnumerable<City> MyCities() => Data.Cities.Where(c => c.Status != CityStatusEnum.Invalid && c.PlayerID == PlayerID);

		private bool Known(int x, int y) => GameView.OnMap(y) && (Data.MapVisibility[x, y] & Bit) != 0;

		public Hello Hello => this.hello ??= new Hello
		{
			Game = "civ1",
			Civ = PlayerID,
			Map = new MapSize { Width = GameView.MapWidth, Height = GameView.MapHeight },
			Directions = this.game.MoveDirections.Skip(1).Take(8).Select(d => new[] { d.X, d.Y }).ToArray(),
			CitySquares = this.game.CityOffsets.Select(d => new[] { d.X, d.Y }).ToArray(),
			MoveFragments = 3,
			UnitTypes = Data.Units.Take(28).Select((u, i) => new UnitType
			{
				Id = i, Name = u.Name, Attack = u.AttackStrength, Defense = u.DefenseStrength, Move = u.MoveCount * 3, Hp = 10, Firepower = 1,
				Cost = u.Cost * 10, Hold = u.TransportCapacity, Domain = (int)u.MovementType, Requires = Number(u.RequiredTechnology),
				ObsoleteBy = Number(u.CancelTechnology),
				Role = (UnitTypeEnum)i switch
				{
					UnitTypeEnum.Diplomat => 6,
					UnitTypeEnum.Caravan => 7,
					_ => u.UnitRoleType switch
					{
						UnitStrategyTypeEnum.Settle => 5,
						UnitStrategyTypeEnum.Defense => 1,
						UnitStrategyTypeEnum.SeaAttack => 2,
						UnitStrategyTypeEnum.AirAttack => 3,
						UnitStrategyTypeEnum.SeaTransport => 4,
						_ => 0
					}
				}
			}).ToArray(),
			Improvements = Enumerable.Range(1, 45).Select(i => new Improvement
			{
				Id = i, Name = Data.GetImprovementType(i).Name, Cost = Data.GetImprovementType(i).Cost * 10, Wonder = i > 24,
				// (the game charges nothing for the Palace, and more for Barracks from Prince on)
				Upkeep = i == 1 ? 0 : Data.GetImprovementType(i).MaintenanceCost + (i == 2 && Data.DifficultyLevel >= 2 ? 1 : 0), Requires = Number(Data.GetImprovementType(i).RequiredDiscovery)
			}).ToArray(),
			Advances = Enumerable.Range(0, 72).Where(i => Data.TechnologyAdvances[i].Name.Length > 0).Select(i => new Advance
			{
				Id = i, Name = Data.TechnologyAdvances[i].Name,
				Requires = [Number(Data.TechnologyAdvances[i].RequiresTechnologyAdvance1), Number(Data.TechnologyAdvances[i].RequiresTechnologyAdvance2)]
			}).ToArray(),
			Terrain = Enumerable.Range(0, 12).Select(i => new TerrainKind
			{
				Id = i, Name = Data.Terrains[i].Name, MoveCost = Data.Terrains[i].MovementCost, Defense = Data.Terrains[i].DefenseBonus,
				Food = Data.Terrains[i].Food, Shields = Data.Terrains[i].Production, Trade = Data.Terrains[i].Trade
			}).ToArray(),
			// (as OpenCiv2 names them)
			Governments = ["Anarchy", "Despotism", "Monarchy", "Communism", "Republic", "Democracy"]
		};

		private static int Number(TechnologyAdvanceEnum advance) => (int)advance is >= 0 and < 72 ? (int)advance : -1;

		public Turn State() => State("state");

		private Turn State(string type)
		{
			Turn turn = new() { Type = type, Number = Data.TurnCount, Year = Data.Year, Civ = DescribeCiv(), SeenUnits = SeenUnits() };

			for (int i = 1; i < Data.PlayerCount; i++)
			{
				if (i != PlayerID && Me.Diplomacy[i].HasFlag(DiplomacyFlagsEnum.Contact) && (Data.ActiveCivilizations & (1 << i)) != 0)
				{
					bool peace = Me.Diplomacy[i].HasFlag(DiplomacyFlagsEnum.Peace);
					turn.Others.Add(new Other
					{
						Civ = i, Name = Data.Players[i].Nation, Peace = peace, War = !peace,
						Embassy = Me.Diplomacy[i].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished)
					});
				}
			}

			NoteUnits();

			foreach (Unit unit in Me.Units.Take(128))
			{
				if (unit.UnitType != UnitTypeEnum.None)
					turn.Units.Add(Describe(unit));
			}

			foreach (City city in Data.Cities)
			{
				if (city.Status == CityStatusEnum.Invalid)
					continue;

				if (city.PlayerID == PlayerID)
				{
					turn.Cities.Add(Describe(city));
				}
				else if (Known(city.Position.X, city.Position.Y) && city.VisibleSize > 0)
				{
					turn.SeenCities.Add(new SeenCity
					{
						Owner = city.PlayerID, Name = this.game.Actions.F0_2459_08c6_GetCityName(city.ID), X = city.Position.X, Y = city.Position.Y,
						Size = city.VisibleSize
					});
				}
			}

			for (int i = 1; i < 22; i++)
			{
				if (Data.WonderCityID[i] is short id && id != -1)
					turn.Wonders.Add(new WonderState { Improvement = i + 24, Owner = id < Data.Cities.Length ? Data.Cities[id].PlayerID : -1 });
			}

			for (int y = 0; y < GameView.MapHeight; y++)
				for (int x = 0; x < GameView.MapWidth; x++)
					AddSquare(turn.Squares, x, y);

			return turn;
		}

		private void AddSquare(List<int[]> squares, int x, int y)
		{
			if (!Known(x, y))
				return;

			MapManagement map = this.game.MapManagement;
			TerrainTypeEnum terrain = map.GetTerrainType(x, y);
			TerrainImprovementFlagsEnum seen = map.F0_2aea_15c1_GetTerrainImprovements(x, y);

			// (the game's bits, one higher, are the protocol's)
			squares.Add([x, y, (int)terrain, map.F0_2aea_1836_CellHasSpecialResource(x, y) ? 1 : 0, terrain == TerrainTypeEnum.River ? 1 : 0,
				((int)seen & 0x7f) << 1, map.F0_2aea_1894_CellHasMinorTribeHut(x, y, terrain) ? 1 : 0]);
		}

		private List<SeenUnit> SeenUnits()
		{
			List<SeenUnit> seen = new();

			for (int i = 0; i < Data.PlayerCount; i++)
			{
				if (i == PlayerID)
					continue;

				foreach (Unit unit in Data.Players[i].Units)
				{
					if (unit.UnitType != UnitTypeEnum.None && (unit.VisibleByPlayer & Bit) != 0)
						seen.Add(new SeenUnit { Owner = i, Type = (int)unit.UnitType, X = unit.Position.X, Y = unit.Position.Y });
				}
			}

			return seen;
		}

		// the game gives the number of a lost unit to the next new one: what was in each place last, and how many units it has had
		private readonly UnitTypeEnum[] lastUnits = Enumerable.Repeat(UnitTypeEnum.None, 128).ToArray();
		private readonly int[] unitsBefore = new int[128];

		/// <summary>Notes which places of the player's units are empty or hold another unit than before.</summary>
		private void NoteUnits()
		{
			for (int i = 0; i < this.lastUnits.Length && i < Me.Units.Length; i++)
			{
				UnitTypeEnum now = Me.Units[i].UnitType;

				if (now != this.lastUnits[i] && this.lastUnits[i] != UnitTypeEnum.None)
					this.unitsBefore[i]++;

				this.lastUnits[i] = now;
			}
		}

		private UnitState Describe(Unit unit) => new()
		{
			Index = unit.ID, Id = unit.ID + 128 * this.unitsBefore[unit.ID], Type = (int)unit.UnitType, X = unit.Position.X, Y = unit.Position.Y, MovesLeft = unit.RemainingMoves, Hp = 10,
			Veteran = unit.Status.HasFlag(UnitStatusEnum.Veteran), HomeCity = unit.HomeCityID,
			Goto = unit.GoToDestination.X == -1 ? null : [unit.GoToDestination.X, unit.GoToDestination.Y],
			Orders = unit.GoToDestination.X != -1 ? 11 : unit.Status.HasFlag(UnitStatusEnum.Fortified) ? 2 :
				unit.Status.HasFlag(UnitStatusEnum.Fortifying) ? 1 : unit.Status.HasFlag(UnitStatusEnum.Sentry) ? 3 :
				(unit.Status & (UnitStatusEnum.SettlerBuildFortress | UnitStatusEnum.SettlerBuildRoadOrRail)) != UnitStatusEnum.None ? 4 : -1
		};

		private CityState Describe(City city)
		{
			// (this works out the city's figures as well)
			int[] options = Options(city);
			int upkeep = city.ActualSize * 2 + this.game.Var_e3c6 *
				(Me.GovernmentType is GovernmentTypeEnum.Anarchy or GovernmentTypeEnum.Despotism ? 1 : 2);

			return new CityState
			{
				Index = city.ID, Id = city.ID, Name = this.game.Actions.F0_2459_08c6_GetCityName(city.ID), X = city.Position.X, Y = city.Position.Y,
				Size = city.ActualSize, FoodBox = city.FoodCount, ShieldBox = city.ShieldsCount,
				Building = city.CurrentProductionID >= 0 ? new Building { UnitType = city.CurrentProductionID } : new Building { Improvement = -city.CurrentProductionID },
				Food = this.game.Var_70da_Arr[0] - upkeep, Shields = this.game.Var_70da_Arr[1] - this.game.Var_d2f6, Trade = this.game.Var_70da_Arr[2],
				Science = this.game.Var_70e6, Tax = this.game.Var_e17a,
				Happy = this.game.Var_70e2_CityHappyCitizenCount, Unhappy = this.game.Var_70e4_CityUnhappyCitizenCount,
				Disorder = city.Status.HasFlag(CityStatusEnum.CivilDisorder), Coastal = city.Status.HasFlag(CityStatusEnum.WaterAccess),
				Worked = city.WorkerFlags & 0x1fffff, Specialists = (int)(city.WorkerFlags >>> 26),
				Improvements = Enumerable.Range(1, 24).Where(i => (city.ImprovementFlags & (1u << (i - 1))) != 0)
					.Concat(Enumerable.Range(25, 21).Where(i => Data.WonderCityID[i - 24] == city.ID)).ToArray(),
				CanBuild = new CanBuild { Units = options.Where(o => o >= 0).ToArray(), Improvements = options.Where(o => o < 0).Select(o => -o).ToArray() },
				BuyCost = BuyCost(city),
				Yields = Yields(city)
			};
		}

		private int[]?[] Yields(City city)
		{
			HashSet<GPoint> taken = new();

			foreach (City other in Data.Cities)
			{
				if (other.Status == CityStatusEnum.Invalid || other.ID == city.ID)
					continue;

				for (int i = 0; i < 21; i++)
				{
					if (i == 20 || (other.WorkerFlags & (1u << i)) != 0)
						taken.Add(Square(other, i));
				}
			}

			int[]?[] yields = new int[]?[21];

			for (int i = 0; i < 21; i++)
			{
				GPoint at = Square(city, i);

				if (!Known(at.X, at.Y) || taken.Contains(at) || this.game.MapManagement.F0_2aea_14e0_GetCellActiveUnitPlayerID(at.X, at.Y) is int owner && owner != -1 && owner != PlayerID)
					continue;

				int Count(CityResourceTypeEnum kind) => this.game.CityWorker.F0_1d12_6abc_GetCityResourceCount(PlayerID, city.ID, at.X, at.Y, kind);

				yields[i] = [Count(CityResourceTypeEnum.Food), Count(CityResourceTypeEnum.Production), Count(CityResourceTypeEnum.Trade)];
			}

			return yields;
		}

		private GPoint Square(City city, int i) =>
			new(this.game.MapManagement.AdjustXPosition(city.Position.X + this.game.CityOffsets[i].X), city.Position.Y + this.game.CityOffsets[i].Y);

		private Civ DescribeCiv() => new()
		{
			Gold = Me.Coins, Tax = Me.TaxRate, Science = Me.ScienceTaxRate, Luxury = 10 - Me.TaxRate - Me.ScienceTaxRate, MaxRate = 10,
			Government = (int)Me.GovernmentType, Researching = Me.ResearchTechnologyID, ResearchProgress = Me.ResearchProgress,
			// (as CityWorker counts the points needed: twice as many after the birth of Christ)
			ResearchCost = Me.DiscoveredTechnologyCount * (Data.Year < 0 ? 1 : 2) *
				Math.Max(Data.DifficultyLevel * 2 + 6 + this.game.Var_d2de, 11 - Me.DiscoveredTechnologyCount),
			Advances = Enumerable.Range(0, 72).Where(Has).ToArray(),
			Spaceship = new Protocol.Spaceship
			{
				Exists = HasShip(PlayerID), Launched = (Data.SpaceshipFlags & GameData.ShipLaunched(PlayerID)) != 0, ArrivalYear = Me.SpaceshipETAYear, Parts = ShipParts(),
				Chance = Me.SpaceshipSuccessRate
			}
		};

		private int[] ShipParts()
		{
			int[] parts = new int[6];

			foreach (sbyte part in Me.SpaceshipData)
			{
				// (three kinds of structurals, each a kind of its own to the game)
				if (part is >= 0 and < 9)
					parts[part < 3 ? 0 : part < 5 ? part - 2 : part - 3]++;
			}

			return parts;
		}

		#endregion
	}
}
