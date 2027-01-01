using OpenCiv1.Graphics;
using Xunit;

namespace OpenCiv1.Tests
{
	/// <summary>A nation that is ahead of the player and loses its capital splits in two, as in the original</summary>
	public class CivilWarTests
	{
		internal const int Human = 1;
		internal const int Rival = 2;
		private const int NewNation = 3;

		/// <summary>Six cities of the rival in a row, the capital at one end, and a human unit in the capital's place</summary>
		internal static OpenCiv1Game Setup()
		{
			OpenCiv1Game game = new OpenCiv1Game(null!) { BotsOnly = true };
			GameData data = game.GameData;

			data.HumanPlayerID = Human;
			data.AIOpponentCount = 2;
			data.ActiveCivilizations = 0b111;
			data.TurnCount = 100;
			data.Players[Human].CityCount = 1;
			data.Players[Human].Ranking = 3;
			data.Players[Rival].Ranking = 7;

			for (int x = 0; x < 80; x++)
			{
				for (int y = 0; y < 50; y++)
				{
					game.MapManagement.SetTerrainType(x, y, TerrainTypeEnum.Grassland);
					game.MapManagement.SetGroupID(x, y, 1);
				}
			}

			for (int i = 0; i < 6; i++)
			{
				City city = data.Cities[i];
				city.Position = new GPoint(10 + (i * 4), 20);
				city.PlayerID = Rival;
				city.Status = CityStatusEnum.None;
				city.ActualSize = 6;
				city.NameID = (byte)i;
				game.MapManagement.F0_2aea_1653_SetTerrainImprovements(city.Position.X, 20, TerrainImprovementFlagsEnum.City);
				game.MapManagement.F0_2aea_138c_SetCityOwner(city.Position.X, 20, Rival);
			}

			data.Cities[0].AddImprovement(ImprovementEnum.Palace);
			Player rival = data.Players[Rival];
			(rival.CityCount, rival.TotalCitySize, rival.Coins, rival.MilitaryPower) = (6, 36, 200, 40);
			rival.GovernmentType = GovernmentTypeEnum.Monarchy;
			(rival.DiscoveredTechnologyCount, rival.DiscoveredTechnologyFlags[0]) = (3, 0x0b);

			return game;
		}

		[Fact]
		public void TakingTheCapitalSplitsTheNation()
		{
			OpenCiv1Game game = Setup();
			GameData data = game.GameData;
			game.UnitManagement.F0_1866_0cf5_CreateUnit(Rival, UnitTypeEnum.Musketeers, data.Cities[5].Position.X, 20);
			game.UnitManagement.F0_1866_0cf5_CreateUnit(Rival, UnitTypeEnum.Militia, data.Cities[1].Position.X, 20);
			int supportedFromAfar = game.UnitManagement.F0_1866_0cf5_CreateUnit(Rival, UnitTypeEnum.Cannon, data.Cities[1].Position.X, 20);
			data.Players[Rival].Units[supportedFromAfar].HomeCityID = 5;
			int inTheField = game.UnitManagement.F0_1866_0cf5_CreateUnit(Rival, UnitTypeEnum.Cavalry, data.Cities[5].Position.X + 1, 20);
			Assert.Equal(5, data.Players[Rival].Units[inTheField].HomeCityID);

			game.Actions.F0_2459_0000_CityTakeover(Human, 0, false);

			// the cities farthest from the lost capital go, until a third of the people has left
			Assert.Equal(new int[] { Human, Rival, Rival, Rival, NewNation, NewNation }, data.Cities.Take(6).Select(city => (int)city.PlayerID));
			Assert.Equal(1, data.Cities.Skip(1).Take(3).Count(city => city.HasImprovement(ImprovementEnum.Palace)));
			Assert.Equal(1, data.Cities.Skip(4).Take(2).Count(city => city.HasImprovement(ImprovementEnum.Palace)));

			// the new nation knows and has what the old one had
			Player newNation = data.Players[NewNation];
			Assert.Equal(0x0b, newNation.DiscoveredTechnologyFlags[0]);
			Assert.Equal(GovernmentTypeEnum.Monarchy, newNation.GovernmentType);
			Assert.Equal(20, newNation.MilitaryPower);
			Assert.Equal(40, data.Players[Rival].MilitaryPower);
			Assert.Equal(12, newNation.TotalCitySize);
			Assert.True(newNation.Diplomacy[Rival].HasFlag(DiplomacyFlagsEnum.Contact | DiplomacyFlagsEnum.Vendetta));
			Assert.True(data.Players[Rival].Diplomacy[NewNation].HasFlag(DiplomacyFlagsEnum.Contact));
			Assert.False(data.Players[Rival].Diplomacy[NewNation].HasFlag(DiplomacyFlagsEnum.Vendetta));

			// its cities keep their defenders, and the old nation's cities keep theirs
			Assert.Equal(
				new[] { UnitTypeEnum.Musketeers, UnitTypeEnum.Cavalry }.Order(),
				newNation.Units.Select(unit => unit.UnitType).Where(type => type != UnitTypeEnum.None).Order());
			Assert.Equal(
				new[] { UnitTypeEnum.Militia, UnitTypeEnum.Cannon }.Order(),
				data.Players[Rival].Units.Select(unit => unit.UnitType).Where(type => type != UnitTypeEnum.None).Order());
		}

		[Fact]
		public void TakingAnotherCityDoesNot()
		{
			OpenCiv1Game game = Setup();

			game.Actions.F0_2459_0000_CityTakeover(Human, 3, false);

			Assert.Equal(5, game.GameData.Cities.Take(6).Count(city => city.PlayerID == Rival));
		}
	}
}
