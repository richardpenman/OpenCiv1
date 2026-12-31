using System.Diagnostics;
using OpenCiv1.Bots;

namespace OpenCiv1.Arena
{
	/// <summary>
	/// Plays two bots against each other over many worlds. Each world is played twice, the second time with the seats
	/// swapped, so that neither bot gains from a better starting place. See README.md.
	/// </summary>
	internal static class Program
	{
		internal sealed record Seat(string Bot, int Score, int Cities, int Citizens, int Technologies, bool Alive);

		private sealed record Result(Seat[] Seats, int Winner, bool BySpaceship, int Turns, uint Fingerprint);

		private static int Main(string[] args)
		{
			string first = "classic", second = "classic";
			int worlds = 4, civilizations = 7, difficulty = 3, turns = 600, seed = 1;
			bool verify = false, saves = false;
			string? earth = null;
			string? human = null;
			string? log = null;

			try
			{
				for (int i = 0; i < args.Length; i++)
				{
					switch (args[i])
					{
						case "--bots": first = args[++i]; second = args[++i]; break;
						case "--worlds": worlds = int.Parse(args[++i]); break;
						case "--civs": civilizations = Math.Clamp(int.Parse(args[++i]), 3, 14); break;
						case "--difficulty": difficulty = Math.Clamp(int.Parse(args[++i]), 0, 4); break;
						case "--turns": turns = int.Parse(args[++i]); break;
						case "--seed": seed = int.Parse(args[++i]); break;
						case "--human": human = args[++i]; break;
						case "--client": new StdioClient(SeatBotList.Create(args[++i]), Console.In, Console.Out).Run(); return 0;
						case "--log": log = args[++i]; break;
						case "--verify": verify = true; break;
						case "--saves": saves = true; break;
						// a game on the Earth map of this folder of pictures
						case "--earth": earth = Path.GetFullPath(args[++i]); break;
						default: throw new ArgumentException($"Unknown option {args[i]}");
					}
				}

				if (human != null && !human.Contains(' '))
					SeatBotList.Create(human);

				BotList.Create(first);
				BotList.Create(second);
			}
			catch (Exception e) when (e is ArgumentException or FormatException or IndexOutOfRangeException)
			{
				Console.Error.WriteLine(e.Message);
				Console.Error.WriteLine("Arena [--bots A B] [--worlds N] [--civs 3-14] [--difficulty 0-4] [--turns N] [--seed N] [--verify | --saves [--log FILE] [--earth ART]]");
				Console.Error.WriteLine("Arena --human BOT [--worlds N] [--civs 3-14] [--difficulty 0-4] [--turns N] [--seed N] [--log FILE]");
				return 2;
			}

			// no original files, and a home folder of its own: the arena never reads or changes the player's games
			string folder = Path.Combine(Path.GetTempPath(), $"openciv1-arena-{Environment.ProcessId}");
			Directory.CreateDirectory(Path.Combine(folder, "data"));
			Environment.SetEnvironmentVariable("OPENCIV1_DATA", Path.Combine(folder, "data"));
			Environment.SetEnvironmentVariable("HOME", folder);
			Environment.SetEnvironmentVariable("USERPROFILE", folder);

			try
			{
				if (earth != null)
				{
					string pictures = Path.Combine(OpenCiv1Game.MainPath, OpenCiv1.Graphics.CustomAssets.FolderName);
					Directory.CreateDirectory(pictures);
					File.Copy(Path.Combine(earth, "MAP.png"), Path.Combine(pictures, "MAP.png"));
				}

				if (human != null)
					return SeatGames.Run(human, seed, worlds, civilizations, difficulty, turns, log);

				if (saves)
					return Saves(seed, worlds, civilizations, difficulty, turns, log, earth != null);

				return verify ? Verify(seed, worlds, civilizations, difficulty, turns) : Compare(first, second, seed, worlds, civilizations, difficulty, turns);
			}
			finally
			{
				Directory.Delete(folder, true);
			}
		}

		/// <summary>The games of a pair of bots, and the summary.</summary>
		private static int Compare(string first, string second, int seed, int worlds, int civilizations, int difficulty, int turns)
		{
			// the seats that play for the first bot: "A" and "B" keep the two apart when they are the same bot
			double[] points = new double[2];
			List<double> shares = new();
			List<Seat>[] seats = { new(), new() };

			for (int world = 0; world < worlds; world++)
			{
				double share = 0;

				for (int swap = 0; swap < 2; swap++)
				{
					int[] side = Enumerable.Range(0, civilizations + 1).Select(i => (i + swap) % 2).ToArray();
					Stopwatch time = Stopwatch.StartNew();
					Result result = Play(seed + world, civilizations, difficulty, turns, i => side[i] == 0 ? first : second);
					int total = 0, own = 0;

					for (int i = 1; i <= civilizations; i++)
					{
						seats[side[i]].Add(result.Seats[i]);
						total += result.Seats[i].Score;
						own += side[i] == 0 ? result.Seats[i].Score : 0;
					}

					points[side[result.Winner]]++;
					share += total == 0 ? 0.5 : (double)own / total;

					Console.WriteLine($"world {seed + world}{(swap == 0 ? "a" : "b")}: {(side[result.Winner] == 0 ? "A" : "B")} wins " +
						$"{(result.BySpaceship ? "by spaceship" : "on score")} after {result.Turns} turns; scores " +
						string.Join(" ", Enumerable.Range(1, civilizations).Select(i => $"{(side[i] == 0 ? "A" : "B")}{result.Seats[i].Score}")) +
						$" ({time.Elapsed.TotalSeconds:0.0} s)");
				}

				shares.Add(share / 2);
			}

			double mean = shares.Average();
			// the worlds are the independent samples: the two games of one are not
			double error = shares.Count < 2 ? double.NaN :
				Math.Sqrt(shares.Sum(s => (s - mean) * (s - mean)) / (shares.Count - 1) / shares.Count);

			Console.WriteLine();

			for (int i = 0; i < 2; i++)
			{
				Console.WriteLine($"{(i == 0 ? "A" : "B")} {(i == 0 ? first : second),-10} won {points[i]} of {worlds * 2}; average civilization: " +
					$"score {seats[i].Average(s => s.Score):0}, {seats[i].Average(s => s.Cities):0.0} cities, {seats[i].Average(s => s.Citizens):0} citizens, " +
					$"{seats[i].Average(s => s.Technologies):0.0} technologies, {seats[i].Count(s => !s.Alive)} of {seats[i].Count} destroyed");
			}

			Console.WriteLine($"A's share of the score: {mean:0.0%}, standard error {error:0.0%} (50% is even)");
			return 0;
		}

		/// <summary>
		/// Checks that the arena can be trusted: a game played again is the same game, and the classic bot plays
		/// exactly as the original's AI does without any bot.
		/// </summary>
		private static int Verify(int seed, int worlds, int civilizations, int difficulty, int turns)
		{
			bool passed = true;

			for (int world = seed; world < seed + worlds; world++)
			{
				uint plain = Play(world, civilizations, difficulty, turns, _ => null).Fingerprint;
				uint again = Play(world, civilizations, difficulty, turns, _ => null).Fingerprint;
				uint classic = Play(world, civilizations, difficulty, turns, _ => "classic").Fingerprint;
				bool same = plain == again && plain == classic;
				passed &= same;
				Console.WriteLine($"world {world}: {(same ? "same" : "DIFFERENT")} (no bot {plain:x8}, again {again:x8}, classic bot {classic:x8})");
			}

			return passed ? 0 : 1;
		}

		/// <summary>
		/// Checks that a game is the same after it is saved and loaded: what a file has less room for than the game, and that
		/// saving the loaded game gives the same file. With a path to keep the game, the strongest civilization in it is the human's.
		/// </summary>
		private static int Saves(int seed, int worlds, int civilizations, int difficulty, int turns, string? keep, bool earth)
		{
			bool passed = true;

			for (int world = seed; world < seed + worlds; world++)
			{
				OpenCiv1Game saved = new(null!);
				saved.StartGameMenu.StartBotGame(civilizations, difficulty, world, 0, earth);

				while (saved.Var_dc48_GameEndType == 0 && saved.GameData.TurnCount < turns)
					saved.GameEngine.F0_1238_0092_GameTurn();

				if (keep != null)
				{
					saved.GameData.HumanPlayerID = (short)Enumerable.Range(1, civilizations).MaxBy(i => saved.GameData.Players[i].Ranking);
					saved.GameData.PlayerFlags = (short)(1 << saved.GameData.HumanPlayerID);
					saved.LoadAndSave.SaveGameData("CIVIL7.SVE");
					File.Copy($"{OpenCiv1Game.ResourcePath}CIVIL7.SVE", $"{keep}.SVE", true);
					File.Copy($"{OpenCiv1Game.ResourcePath}CIVIL7.MAP", $"{keep}.MAP", true);
				}

				// (the last player of a big game has the highest bits)
				saved.GameData.SpaceshipFlags |= GameData.ShipBuilt(civilizations) | GameData.ShipLaunched(civilizations);

				OpenCiv1Game loaded = new(null!);
				bool read = saved.LoadAndSave.SaveGameData("CIVIL8.SVE") && loaded.LoadAndSave.LoadGameData("CIVIL8.SVE") &&
					loaded.LoadAndSave.SaveGameData("CIVIL9.SVE");
				string[] before = Lines(saved.GameData), after = Lines(loaded.GameData);
				string? difference = before.Zip(after).Where(p => p.First != p.Second).Select(p => $"{p.First} -> {p.Second}").FirstOrDefault();
				bool sameFile = read && new[] { "SVE", "MAP" }.All(e => File.ReadAllBytes($"{OpenCiv1Game.ResourcePath}CIVIL8.{e}").AsSpan()
					.SequenceEqual(File.ReadAllBytes($"{OpenCiv1Game.ResourcePath}CIVIL9.{e}")));
				bool same = sameFile && before.Length == after.Length && difference == null;
				passed &= same;
				Console.WriteLine($"world {world}, turn {saved.GameData.TurnCount}: {(same ? "same" : "DIFFERENT")} ({before.Length} things compared, " +
					$"{(sameFile ? "same file" : "another file")}{(difference == null ? "" : $", {difference}")}) {loaded.LoadAndSave.ReadGameInfoFromFile("CIVIL8.SVE", out _).Trim()}");
			}

			return passed ? 0 : 1;

			static string[] Lines(GameData data)
			{
				List<string> lines = [$"spaceships {data.SpaceshipFlags:x}", $"active {data.ActiveCivilizations:x}", $"discoverers {string.Join(" ", data.TechnologyFirstDiscoveredBy)}"];

				foreach (City city in data.Cities.Where(c => c.Status != CityStatusEnum.Invalid))
					lines.Add($"city {city.ID} {city.PlayerID} {city.NameID} {city.ActualSize} trade {string.Join(" ", city.TradeCityIDs)} built {city.ImprovementFlags:x}");

				for (int i = 0; i < data.PlayerCount; i++)
				{
					Player player = data.Players[i];
					lines.Add($"player {i} {player.Nation} {player.Coins} {player.Ranking} {string.Join(" ", player.Diplomacy.Select(d => (int)d))} {string.Join(" ", player.UnitsDestroyed)}");

					foreach (Unit unit in player.Units.Take(128).Where(u => u.UnitType != UnitTypeEnum.None))
						lines.Add($"unit {i} {unit.ID} {unit.UnitType} {unit.Position} home {unit.HomeCityID} seen {unit.VisibleByPlayer:x} next {unit.NextUnitID}");
				}

				for (int x = 0; x < 80; x++)
				{
					for (int y = 0; y < 50; y++)
						lines.Add($"square {x} {y}: {data.MapVisibility[x, y]:x} {data.Map.GetPixel(x + 80, y)} {data.Map.GetPixel(x + 160, y)}");
				}

				return lines.ToArray();
			}
		}

		private static Result Play(int seed, int civilizations, int difficulty, int turns, Func<int, string?> botOf)
		{
			OpenCiv1Game game = new(null!);
			GameData data = game.GameData;

			for (int i = 1; i <= civilizations; i++)
			{
				if (botOf(i) is string name)
					game.Bots[i] = BotList.Create(name);
			}

			game.StartGameMenu.StartBotGame(civilizations, difficulty, seed);

			uint fingerprint = 2166136261;

			while (game.Var_dc48_GameEndType == 0 && data.TurnCount < turns)
			{
				game.GameEngine.F0_1238_0092_GameTurn();

				foreach (Player player in data.Players)
				{
					Add(player.Coins);
					Add(player.DiscoveredTechnologyCount);

					foreach (Unit unit in player.Units)
						Add((int)unit.UnitType * 65536 + unit.Position.X * 256 + unit.Position.Y);
				}

				foreach (City city in data.Cities)
					Add((int)city.Status * 65536 + city.ActualSize * 256 + city.CurrentProductionID);
			}

			Seat[] seats = Enumerable.Range(0, data.PlayerCount).Select(i => Describe(game, i)).ToArray();
			bool bySpaceship = game.BotsSpaceWinner > 0;
			int winner = bySpaceship ? game.BotsSpaceWinner : Enumerable.Range(1, civilizations).MaxBy(i => seats[i].Score);

			return new Result(seats, winner, bySpaceship, data.TurnCount, fingerprint);

			void Add(int value) => fingerprint = (fingerprint ^ (uint)value) * 16777619;
		}

		/// <summary>A civilization's state, with the score by which the game itself ranks the players.</summary>
		internal static Seat Describe(OpenCiv1Game game, int playerID)
		{
			GameData data = game.GameData;
			Player player = data.Players[playerID];
			City[] cities = data.Cities.Where(c => c.Status != CityStatusEnum.Invalid && c.PlayerID == playerID).ToArray();
			int citizens = cities.Sum(c => c.ActualSize);
			int army = player.Units.Where(u => u.UnitType != UnitTypeEnum.None).Sum(u => (int)data.Units[(int)u.UnitType].Cost);
			bool alive = (data.ActiveCivilizations & (1 << playerID)) != 0;
			int score = alive ? player.Coins / 32 + citizens * 8 + player.DiscoveredTechnologyCount + army : 0;

			return new Seat(game.Bots[playerID]?.Name ?? "", score, cities.Length, citizens, player.DiscoveredTechnologyCount, alive);
		}
	}
}
