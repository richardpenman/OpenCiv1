using OpenCiv1.Graphics;
using Xunit;

namespace OpenCiv1.Tests
{
	/// <summary>Rules of the original that had been lost or changed when it was rewritten</summary>
	public class OriginalRuleTests
	{
		private const int Human = CivilWarTests.Human;
		private const int Rival = CivilWarTests.Rival;

		/// <summary>The rival's cities, one of them the human's, and a diplomat of the rival's beside it</summary>
		private static (OpenCiv1Game Game, City City, int Diplomat) WithDiplomat(int playerID)
		{
			OpenCiv1Game game = CivilWarTests.Setup();
			City city = game.GameData.Cities[2];
			city.PlayerID = Human;
			city.CurrentProductionID = (sbyte)UnitTypeEnum.Militia;
			city.ShieldsCount = 20;
			game.MapManagement.F0_2aea_138c_SetCityOwner(city.Position.X, city.Position.Y, Human);
			game.GameData.Players[Rival].DiscoveredTechnologyFlags[0] = 0;
			int diplomat = game.UnitManagement.F0_1866_0cf5_CreateUnit(playerID, UnitTypeEnum.Diplomat, city.Position.X + 1, city.Position.Y);

			return (game, city, diplomat);
		}

		[Theory]
		[InlineData(Rival, false)]	// nothing new to steal
		[InlineData(Rival, true)]	// robbed before: this never ended
		[InlineData(0, false)]		// barbarians do not steal
		public void AComputerPlayersDiplomatSabotagesWhenItCannotSteal(int playerID, bool robbed)
		{
			(OpenCiv1Game game, City city, int diplomat) = WithDiplomat(playerID);

			if (robbed)
				city.Status |= CityStatusEnum.TechnologyStolen;

			game.DiplomatActions.F22_0000_0000_DiplomatActionOnCity(playerID, diplomat, city.ID);

			Assert.Equal(0, city.ShieldsCount);
			Assert.Equal(UnitTypeEnum.None, game.GameData.Players[playerID].Units[diplomat].UnitType);
		}

		[Fact]
		public void AtPeaceItDoesNothing()
		{
			(OpenCiv1Game game, City city, int diplomat) = WithDiplomat(Rival);
			game.GameData.Players[Human].Diplomacy[Rival] |= DiplomacyFlagsEnum.Peace;

			game.DiplomatActions.F22_0000_0000_DiplomatActionOnCity(Rival, diplomat, city.ID);

			Assert.Equal(20, city.ShieldsCount);
			Assert.Equal(UnitTypeEnum.None, game.GameData.Players[Rival].Units[diplomat].UnitType);
		}

		[Theory]
		[InlineData(1.5, false)]
		[InlineData(2.0, true)]
		public void AComputerPlayerBribesWithHalfItsMoney(double timesThePrice, bool bribes)
		{
			(OpenCiv1Game game, City city, int diplomat) = WithDiplomat(Rival);
			GameData data = game.GameData;
			int victim = game.UnitManagement.F0_1866_0cf5_CreateUnit(Human, UnitTypeEnum.Cavalry, city.Position.X, city.Position.Y + 2);
			data.Players[Human].Coins = 0;
			// no palace: the distance counts as 16
			int price = ((750 / 18) * data.Units[(int)UnitTypeEnum.Cavalry].Cost) / 2;
			data.Players[Rival].Coins = (short)(price * timesThePrice);

			game.DiplomatActions.F22_0000_0639_DiplomatInteractionWithUnit(Rival, diplomat, Human, victim);

			Assert.Equal(bribes, data.Players[Human].Units[victim].UnitType == UnitTypeEnum.None);
		}

		[Fact]
		public void AComputerPlayersUnitFindsItsWayOverLandItHasNotSeen()
		{
			OpenCiv1Game game = CivilWarTests.Setup();
			int id = game.UnitManagement.F0_1866_0cf5_CreateUnit(Rival, UnitTypeEnum.Cavalry, 40, 30);
			Unit unit = game.GameData.Players[Rival].Units[id];
			unit.GoToDestination = new GPoint(60, 30);

			Assert.InRange(game.UnitGoTo.GetNextGoToMove(Rival, id), 1, 8);
			Assert.Equal(new GPoint(60, 30), unit.GoToDestination);
		}

		[Theory]
		[InlineData(60)]	// the coast
		[InlineData(66)]	// inland
		public void AComputerPlayersShipSailsTowardsLand(int x)
		{
			OpenCiv1Game game = CivilWarTests.Setup();

			for (int i = 30; i < 60; i++)
			{
				for (int j = 0; j < 50; j++)
				{
					game.MapManagement.SetTerrainType(i, j, TerrainTypeEnum.Water);
					game.MapManagement.SetGroupID(i, j, 2);
				}
			}

			game.GameData.Oceans[2].Size = 1500;
			int id = game.UnitManagement.F0_1866_0cf5_CreateUnit(Rival, UnitTypeEnum.Sail, 45, 30);
			Unit unit = game.GameData.Players[Rival].Units[id];
			unit.GoToDestination = new GPoint(x, 30);

			int direction = game.UnitGoTo.GetNextGoToMove(Rival, id);

			Assert.InRange(direction, 1, 8);
			Assert.Equal(1, game.MoveDirections[direction].X);
			Assert.Equal(new GPoint(x, 30), unit.GoToDestination);
		}

		[Fact]
		public void TheLargeSpaceshipStartsWithItsFirstBeam()
		{
			SpaceshipCell cell = TestGame.Game.GameData.SpaceshipCells[33];

			Assert.Equal((11, 5, 1), (cell.X, cell.Y, cell.BitmapIndex));
			Assert.Equal(67, TestGame.Game.GameData.SpaceshipCells.Length);
		}

		/// <summary>The land of a new world keeps two columns away from the map's edge, and fills about as much as the player asked for</summary>
		[Theory]
		[InlineData(0)]
		[InlineData(1)]
		[InlineData(2)]
		public void NewWorldsHaveTheOriginalsLand(int landMass)
		{
			for (int seed = 1; seed <= 8; seed++)
			{
				OpenCiv1Game game = new OpenCiv1Game(null!) { BotsOnly = true };
				game.Graphics.AllocateScreen(2);
				game.GameData.RandomSeed = (ushort)(seed * 1000);
				game.Var_7ef6_PlanetLandMass = landMass;
				(game.Var_7ef8_PlanetTemperature, game.Var_7efa_PlanetClimate, game.Var_7efc_PlanetAge) = (1, 1, 1);
				game.MapInitAndIntro.MakeMap();

				int land = 0;

				for (int y = 2; y < 48; y++)
				{
					for (int x = 0; x < 80; x++)
					{
						bool isLand = game.MapManagement.GetTerrainType(x, y) != TerrainTypeEnum.Water;
						Assert.False(isLand && (x < 2 || x > 77), $"land at {x}, {y} of world {seed}");
						land += isLand ? 1 : 0;
					}
				}

				// (clouds of land overlap, so there is less land than was drawn)
				Assert.InRange(land, (320 * landMass + 640) / 2, (320 * landMass + 640) * 13 / 10);

				if (Environment.GetEnvironmentVariable("WORLDS") is string folder)
					File.WriteAllLines(Path.Combine(folder, $"{landMass}-{seed}.txt"), Enumerable.Range(0, 50).Select(y =>
						string.Concat(Enumerable.Range(0, 80).Select(x => (char)('A' + (int)game.MapManagement.GetTerrainType(x, y))))));
			}
		}
	}
}
