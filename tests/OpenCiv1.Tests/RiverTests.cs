using Xunit;
using Xunit.Abstractions;

namespace OpenCiv1.Tests
{
	/// <summary>
	/// The rivers of the worlds the game makes: each river, with everything that runs into it, reaches the sea, and at one place
	/// </summary>
	public class RiverTests
	{
		private readonly ITestOutputHelper output;

		public RiverTests(ITestOutputHelper output) => this.output = output;

		/// <summary>
		/// The rivers (squares joined side by side) of the world: how many squares each has, and how many of them lie at the sea
		/// </summary>
		private static List<(int Squares, int Mouths)> Rivers(OpenCiv1Game game)
		{
			TerrainTypeEnum At((int X, int Y) at) => game.MapManagement.GetTerrainType(at.X, at.Y);

			IEnumerable<(int X, int Y)> Beside((int X, int Y) at, TerrainTypeEnum terrain) =>
				new[] { (X: (at.X + 1) % 80, at.Y), (X: (at.X + 79) % 80, at.Y), (at.X, Y: at.Y + 1), (at.X, Y: at.Y - 1) }
					.Where(p => p.Y is >= 0 and < 50 && At(p) == terrain);

			List<(int Squares, int Mouths)> rivers = new();
			HashSet<(int X, int Y)> seen = new();

			for (int i = 0; i < 80 * 50; i++)
			{
				(int X, int Y) start = (i % 80, i / 80);

				if (At(start) != TerrainTypeEnum.River || !seen.Add(start))
					continue;

				int squares = 0;
				int mouths = 0;
				Queue<(int X, int Y)> toLeave = new([start]);

				while (toLeave.TryDequeue(out (int X, int Y) at))
				{
					squares++;
					mouths += Beside(at, TerrainTypeEnum.Water).Any() ? 1 : 0;

					foreach ((int X, int Y) next in Beside(at, TerrainTypeEnum.River).Where(seen.Add))
						toLeave.Enqueue(next);
				}

				rivers.Add((squares, mouths));
			}

			return rivers;
		}

		[Fact]
		public void EveryRiverOfANewWorldReachesTheSeaAtOnePlace()
		{
			List<(int Squares, int Mouths)> rivers = new();
			const int Worlds = 54;

			for (int i = 0; i < Worlds; i++)
			{
				OpenCiv1Game game = new(null!) { BotsOnly = true };
				game.Graphics.AllocateScreen(2);
				game.Var_7ef6_PlanetLandMass = i % 3;
				game.Var_7ef8_PlanetTemperature = i / 3 % 3;
				game.Var_7efa_PlanetClimate = i / 9 % 3;
				game.GameData.RandomSeed = (ushort)(100 + i);
				game.MapInitAndIntro.MakeMap();
				rivers.AddRange(Rivers(game));
			}

			this.output.WriteLine($"{(double)rivers.Count / Worlds:0.0} rivers with {(double)rivers.Sum(r => r.Squares) / Worlds:0.0} squares a world, " +
				$"{rivers.Count(r => r.Mouths == 0)} of {rivers.Count} without a mouth, {rivers.Count(r => r.Mouths > 1)} with more than one");
			Assert.True(rivers.Count > Worlds * 3);
			Assert.DoesNotContain(rivers, r => r.Mouths != 1);
		}
	}
}
