using Xunit;

namespace OpenCiv1.Tests
{
	public class MapSeamTests
	{
		// the map's layers lie side by side in one bitmap: a column off the map must be the one across the
		// east-west seam, not the first or last column of the next layer
		[Theory]
		[InlineData(80, 0)]
		[InlineData(-1, 79)]
		[InlineData(81, 1)]
		public void LookUpsCrossTheSeam(int outside, int inside)
		{
			OpenCiv1Game game = TestGame.Game;
			MapManagement map = game.MapManagement;
			const int y = 20;

			map.F0_2aea_16ee_ClearTerrainImprovements(inside, y, (TerrainImprovementFlagsEnum)0xff);
			map.F0_2aea_1653_SetTerrainImprovements(outside, y, TerrainImprovementFlagsEnum.Irrigation);
			map.SetGroupID(outside, y, 5);
			game.GameData.Players[3].Units[0].UnitType = UnitTypeEnum.Militia;
			game.GameData.Players[3].Units[0].Position = new(inside, y);
			game.GameData.Players[3].Units[0].NextUnitID = -1;
			map.F0_2aea_13cb_SetCellPlayerID(outside, y, 3, 0);

			try
			{
				Assert.True(map.F0_2aea_1585_GetVisibleTerrainImprovements(inside, y).HasFlag(TerrainImprovementFlagsEnum.Irrigation));
				Assert.Equal(map.F0_2aea_1585_GetVisibleTerrainImprovements(inside, y), map.F0_2aea_1585_GetVisibleTerrainImprovements(outside, y));
				Assert.Equal(5, map.F0_2aea_1942_GetGroupID(inside, y));
				Assert.Equal(5, map.F0_2aea_1942_GetGroupID(outside, y));
				Assert.Equal(3, map.F0_2aea_14e0_GetCellActiveUnitPlayerID(inside, y));
				Assert.Equal(3, map.F0_2aea_14e0_GetCellActiveUnitPlayerID(outside, y));
				Assert.Equal(0, map.F0_2aea_1458_GetCellActiveUnitID(outside, y));
				Assert.Equal(3, map.F0_2aea_1369_GetCityOwner(outside, y));
			}
			finally
			{
				map.F0_2aea_1412_SetCellActivePlayerID(inside, y, 3, 0);
				map.F0_2aea_16ee_ClearTerrainImprovements(inside, y, TerrainImprovementFlagsEnum.Irrigation);
				map.SetGroupID(inside, y, 0);
				game.GameData.Players[3].Units[0].UnitType = UnitTypeEnum.None;
			}
		}
	}
}
