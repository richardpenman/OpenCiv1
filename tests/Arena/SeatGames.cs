using System.Diagnostics;
using OpenCiv1.Bots;
using OpenCiv1.Bots.Protocol;

namespace OpenCiv1.Arena
{
	/// <summary>
	/// Games of one bot in the human player's seat, by the human's rules at the chosen difficulty, against the game's own
	/// computer players. The bot wins by conquest or if its spaceship arrives first.
	/// </summary>
	internal static class SeatGames
	{
		private const int SeatID = 1;

		private static readonly System.Text.Json.JsonSerializerOptions Json = new()
		{
			PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.SnakeCaseLower
		};

		public static int Run(string bot, int seed, int worlds, int civilizations, int difficulty, int turns, string? logFile)
		{
			int won = 0, first = 0;
			using StreamWriter? log = logFile == null ? null : new StreamWriter(logFile);

			for (int world = seed; world < seed + worlds; world++)
			{
				Stopwatch time = Stopwatch.StartNew();
				(string ending, bool victory, int rank, string line) = Play(bot, world, civilizations, difficulty, turns, log);
				won += victory ? 1 : 0;
				first += rank == 1 ? 1 : 0;
				Console.WriteLine($"world {world}: {(victory ? "WON" : "lost")} {ending}; rank {rank}; {line} ({time.Elapsed.TotalSeconds:0.0} s)");
			}

			Console.WriteLine($"{bot} at level {difficulty}: won {won} of {worlds}, first by score in {first}");
			return 0;
		}

		private static (string Ending, bool Victory, int Rank, string Line) Play(string bot, int seed, int civilizations, int difficulty, int turns, StreamWriter? log)
		{
			OpenCiv1Game game = new(null!);
			GameData data = game.GameData;
			ISeatBot player = SeatBotList.Create(bot);

			if (player is Strategist strategist && log != null)
				strategist.Log = line => log.WriteLine($"{seed} t{data.TurnCount} . {line}");

			game.Seat = new PlayerSeat(game, log == null ? player : new Logged(player, line => log.WriteLine($"{seed} t{data.TurnCount} . {line}")));
			game.StartGameMenu.StartBotGame(civilizations, difficulty, seed, SeatID);
			Program.Seat last = Program.Describe(game, SeatID);
			Dictionary<int, string> own = new();

			while (game.Var_dc48_GameEndType == 0 && data.TurnCount < turns)
			{
				game.GameEngine.F0_1238_0092_GameTurn();
				Program.Seat now = Program.Describe(game, SeatID);

				foreach (City city in data.Cities)
				{
					if (city.Status != CityStatusEnum.Invalid && city.PlayerID == SeatID)
					{
						own[city.ID] = $"size {city.ActualSize}, food {city.FoodCount}, builds {city.CurrentProductionID}, enemies {data.Players.Where((_, i) => i != SeatID).Sum(p => p.Units.Count(u => u.UnitType != UnitTypeEnum.None && Math.Abs(u.Position.X - city.Position.X) <= 2 && Math.Abs(u.Position.Y - city.Position.Y) <= 2))}, {(city.HasImprovement(ImprovementEnum.CityWalls) ? "walls, " : "")}" +
							string.Join(" ", data.Players[SeatID].Units.Where(u => u.UnitType != UnitTypeEnum.None && u.Position == city.Position).Select(u => u.UnitType));
					}
					else if (own.Remove(city.ID, out string? was))
						log?.WriteLine($"{seed} t{data.TurnCount} . CITY LOST {city.ID} at {city.Position}, now {(city.Status == CityStatusEnum.Invalid ? "gone" : $"player {city.PlayerID}")}; it had {was}");
				}

				if (log != null && (now.Cities < last.Cities || data.TurnCount % 10 == 0))
				{
					Player me = data.Players[SeatID];
					var units = me.Units.Where(u => u.UnitType != UnitTypeEnum.None).GroupBy(u => u.UnitType).Select(g => $"{g.Count()} {g.Key}");
					string others = string.Join(" ", Enumerable.Range(2, civilizations - 1).Select(i => Program.Describe(game, i))
						.Select(s => $"{s.Score}/{s.Cities}c/{s.Technologies}t"));
					log.WriteLine($"{seed} t{data.TurnCount} y{data.Year}{(now.Cities < last.Cities ? " LOST A CITY" : "")}: score {now.Score}, {now.Cities} cities, " +
						$"{now.Citizens} citizens, {now.Technologies} techs, {me.Coins} gold, gov {me.GovernmentType}, tax {me.TaxRate} sci {me.ScienceTaxRate}, " +
						$"{string.Join(", ", units)} | {others}");
				}

				if (log != null && data.TurnCount % 50 == 0)
				{
					bool Knows(int player, int advance) => game.GameEngine.F0_1ade_22b5_PlayerHasTechnology(player, (TechnologyAdvanceEnum)advance);

					// what the rivals know and the seat doesn't, which the seat itself can't see
					log.WriteLine($"{seed} t{data.TurnCount} . HIDDEN knows {Enumerable.Range(0, 72).Count(i => Knows(SeatID, i))}, others together {Enumerable.Range(0, 72).Count(i => !Knows(SeatID, i) && Enumerable.Range(1, civilizations).Any(j => j != SeatID && Knows(j, i)))} more: " +
						string.Join("; ", Enumerable.Range(1, civilizations).Where(j => j != SeatID && data.Players[j].CityCount > 0).Select(j =>
							$"{j}: {Enumerable.Range(0, 72).Count(i => Knows(j, i))} ({Enumerable.Range(0, 72).Count(i => Knows(j, i) && !Knows(SeatID, i))} new) {data.Players[SeatID].Diplomacy[j]}")));
				}

				if (Environment.GetEnvironmentVariable("ARENA_STATE") is string file && data.TurnCount % 10 == 0)
				{
					Turn state = ((IGameLink)game.Seat).State();
					state.Squares.Clear();
					File.AppendAllText(file, System.Text.Json.JsonSerializer.Serialize(state, Json) + "\n");
				}

				last = now;
			}

			Program.Seat[] seats = Enumerable.Range(1, civilizations).Select(i => Program.Describe(game, i)).ToArray();
			int rank = 1 + seats.Skip(1).Count(s => s.Score > seats[0].Score);
			bool conquest = seats[0].Alive && seats.Skip(1).All(s => !s.Alive);
			bool space = game.BotsSpaceWinner == SeatID;
			string ending = conquest ? "conquest" : space ? "spaceship" : !seats[0].Alive || seats[0].Cities == 0 ? "destroyed" :
				game.BotsSpaceWinner > 0 ? "another's spaceship" : "time ran out";

			game.Seat.Over(new GameOver { Won = conquest || space, Reason = conquest ? "conquest" : space ? "spaceship" : ending == "destroyed" ? "defeat" :
				game.BotsSpaceWinner > 0 ? "lost" : "retired", Score = seats[0].Score, Turn = data.TurnCount, Year = data.Year });

			return ($"{ending} in {data.Year}", conquest || space, rank,
				$"score {seats[0].Score}, {seats[0].Cities} cities, {seats[0].Technologies} technologies; others {string.Join(" ", seats.Skip(1).Select(s => s.Score))}");
		}

		/// <summary>Writes down what a bot is asked and told, and what it answers.</summary>
		private sealed class Logged(ISeatBot bot, Action<string> write) : ISeatBot
		{
			public string Name => bot.Name;

			public void PlayTurn(IGameLink game, Turn turn) => bot.PlayTurn(game, turn);

			public int Answer(Question question)
			{
				int answer = bot.Answer(question);

				if (question.Ask is not ("research" or "caravan" or "spaceship_component" or "spaceship_module"))
				{
					Option? chosen = question.Options.Find(o => o.Id == answer);
					write($"ASKED {question.Ask ?? question.Section} {question.Civ} {string.Join(" ", question.Text)} {question.Gold} -> {chosen?.Role ?? chosen?.Text}");
				}

				return answer;
			}

			public void Tell(Message message)
			{
				string text = string.Join(" ", message.Text);

				if (!text.Contains("Trade route") && !text.Contains(" builds"))
					write($"TOLD {text}");
			}

			public void Over(GameOver over) => bot.Over(over);
		}
	}
}
