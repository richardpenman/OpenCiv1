using OpenCiv1.Bots;
using Xunit;

namespace OpenCiv1.Tests
{
	/// <summary>Whole games between bots: the same as in tests/Arena, but short.</summary>
	public class BotTests
	{
		private static OpenCiv1Game Play(int seed, int turns, Func<IBot?> bot)
		{
			OpenCiv1Game game = new(null!);

			for (int i = 1; i < 8; i++)
				game.Bots[i] = bot();

			game.StartGameMenu.StartBotGame(6, 3, seed);

			while (game.GameData.TurnCount < turns)
				game.GameEngine.F0_1238_0092_GameTurn();

			return game;
		}

		private static string Describe(OpenCiv1Game game) => string.Join(" ", game.GameData.Players.Select(p =>
			$"{p.Coins},{p.DiscoveredTechnologyCount},{p.TotalCitySize}:" +
			string.Join("/", p.Units.Select(u => $"{(int)u.UnitType}.{u.Position.X}.{u.Position.Y}"))));

		/// <summary>The bot interface must not change how the original's AI plays.</summary>
		[Fact]
		public void ClassicBotPlaysAsTheGameWithoutBots()
		{
			Assert.Equal(Describe(Play(20, 120, () => null)), Describe(Play(20, 120, () => new ClassicBot())));
		}

		/// <summary>
		/// The computer's civilizations found new cities (they once built soldiers only: the price of a unit was
		/// left out of the choice of what to build).
		/// </summary>
		[Fact]
		public void ComputerPlayersExpand()
		{
			OpenCiv1Game game = Play(20, 150, () => null);
			int cities = game.GameData.Cities.Count(c => c.Status != CityStatusEnum.Invalid && c.PlayerID != 0);

			Assert.True(cities >= 10, $"six civilizations have only {cities} cities after 150 turns");
		}

		/// <summary>The builder bot founds more cities than the original's AI in the same world.</summary>
		[Fact]
		public void BuilderExpandsFasterThanTheOriginalAI()
		{
			static int Cities(OpenCiv1Game game) => game.GameData.Cities.Count(c => c.Status != CityStatusEnum.Invalid && c.PlayerID != 0);

			Assert.True(Cities(Play(20, 120, () => new BuilderBot())) > Cities(Play(20, 120, () => new ClassicBot())));
		}

		/// <summary>Checks at every decision that the bot is shown only what its civilization knows.</summary>
		private sealed class WatchingBot : ClassicBot
		{
			public int Decisions;

			public override int MoveUnit(GameView view, int unitID)
			{
				UnitInfo unit = view.MyUnit(unitID);
				Assert.Equal(view.PlayerID, unit.PlayerID);
				Assert.True(view.IsKnown(unit.X, unit.Y));
				Assert.All(view.OtherCities, city => Assert.True(view.IsKnown(city.X, city.Y)));
				Assert.All(view.OtherUnits, other => Assert.NotEqual(view.PlayerID, other.PlayerID));
				this.Decisions++;
				return base.MoveUnit(view, unitID);
			}

			public override int ChooseProduction(GameView view, int cityID, int[] options)
			{
				Assert.NotEmpty(options);
				this.Decisions++;
				// an answer that is not one of the options leaves the choice to the game
				return 12345;
			}
		}

		[Fact]
		public void BotsSeeOnlyWhatTheirCivilizationKnows()
		{
			List<WatchingBot> bots = new();
			Play(21, 80, () =>
			{
				bots.Add(new WatchingBot());
				return bots[^1];
			});

			Assert.True(bots.Sum(b => b.Decisions) > 500);
		}
	}
}
