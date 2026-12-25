using OpenCiv1.Graphics;
using Xunit;

namespace OpenCiv1.Tests
{
	public class DistanceTests
	{
		// the original's routines at 0x2dc4:0x0289 and 0x2dc4:0x0243, and the number of moves for finding paths
		[Theory]
		[InlineData(10, 10, 10, 10, 0, 0, 0)]
		[InlineData(10, 10, 11, 11, 1, 3, 1)]
		[InlineData(10, 10, 14, 13, 5, 11, 4)]
		[InlineData(10, 10, 13, 16, 7, 15, 6)]
		[InlineData(2, 10, 78, 10, 4, 8, 4)]
		[InlineData(78, 20, 2, 26, 8, 16, 6)]
		[InlineData(0, 0, 40, 10, 45, 90, 40)]
		public void DistancesAreTheOriginals(int x, int y, int x1, int y1, int distance, int fine, int moves)
		{
			MapManagement map = TestGame.Game.MapManagement;

			Assert.Equal(distance, map.GetDistance(x, y, x1, y1));
			Assert.Equal(distance, map.GetDistance(x1, y1, x, y));
			Assert.Equal(fine, map.GetFineDistance(x1 - x, y1 - y));
			Assert.Equal(moves, map.GetMoveCount(new GPoint(x, y), new GPoint(x1, y1)));
		}
	}
}
