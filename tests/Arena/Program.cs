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
			bool verify = false;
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
						case "--civs": civilizations = Math.Clamp(int.Parse(args[++i]), 3, 7); break;
						case "--difficulty": difficulty = Math.Clamp(int.Parse(args[++i]), 0, 4); break;
						case "--turns": turns = int.Parse(args[++i]); break;
						case "--seed": seed = int.Parse(args[++i]); break;
						case "--human": human = args[++i]; break;
						case "--client": new StdioClient(SeatBotList.Create(args[++i]), Console.In, Console.Out).Run(); return 0;
						case "--log": log = args[++i]; break;
						case "--verify": verify = true; break;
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
				Console.Error.WriteLine("Arena [--bots A B] [--worlds N] [--civs 3-7] [--difficulty 0-4] [--turns N] [--seed N] [--verify]");
				Console.Error.WriteLine("Arena --human BOT [--worlds N] [--civs 3-7] [--difficulty 0-4] [--turns N] [--seed N] [--log FILE]");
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
				if (human != null)
					return SeatGames.Run(human, seed, worlds, civilizations, difficulty, turns, log);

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
					int[] side = Enumerable.Range(0, 8).Select(i => (i + swap) % 2).ToArray();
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

		private static Result Play(int seed, int civilizations, int difficulty, int turns, Func<int, string?> botOf)
		{
			OpenCiv1Game game = new(null!);
			GameData data = game.GameData;

			for (int i = 1; i < 8; i++)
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

			Seat[] seats = Enumerable.Range(0, 8).Select(i => Describe(game, i)).ToArray();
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
