using OpenCiv1.Graphics;
using Xunit;

namespace OpenCiv1.Tests
{
	/// <summary>Crashes that only came after hundreds of turns of games between bots</summary>
	public class LongGameTests
	{
		private const int Row = 30;

		/// <summary>A strip of irrigated grassland on both sides of the map's east-west seam, known to player 3</summary>
		private static OpenCiv1Game Strip()
		{
			OpenCiv1Game game = TestGame.Game;

			for (int x = -5; x <= 5; x++)
			{
				game.MapManagement.SetTerrainType(x, Row, TerrainTypeEnum.Grassland);
				game.MapManagement.SetGroupID(x, Row, 1);
				game.MapManagement.F0_2aea_1653_SetTerrainImprovements(x, Row, TerrainImprovementFlagsEnum.Irrigation);
				game.GameData.MapVisibility[game.MapManagement.AdjustXPosition(x), Row] = 1 << 3;
			}

			return game;
		}

		[Fact]
		public void SettlersWithoutAHomeCityCanLookAtASquare()
		{
			// (a square worth more than two asked whether city -1 celebrates)
			Assert.InRange(Strip().CityWorker.F0_1d12_6abc_GetCityResourceCount(3, -1, 2, Row, CityResourceTypeEnum.Food), 2, 3);
		}

		[Theory]
		[InlineData(79, 82, 2)]
		[InlineData(0, -2, 78)]
		public void ADestinationAcrossTheSeamIsAColumnOfTheMap(int from, int outside, int inside)
		{
			OpenCiv1Game game = Strip();
			Unit unit = game.GameData.Players[3].Units[1];

			(unit.PlayerID, unit.ID, unit.NextUnitID) = (3, 1, -1);
			unit.UnitType = UnitTypeEnum.Militia;
			unit.Position = new GPoint(from, Row);
			unit.GoToDestination = new GPoint(outside, Row);
			unit.GoToPath.Clear();

			try
			{
				Assert.NotEqual(-1, game.UnitGoTo.GetNextGoToMove(unit, true));
				Assert.Equal(new GPoint(inside, Row), unit.GoToDestination);
			}
			finally
			{
				unit.UnitType = UnitTypeEnum.None;
				unit.GoToDestination = OpenCiv1Game.InvalidPosition;
			}
		}
	}
}
