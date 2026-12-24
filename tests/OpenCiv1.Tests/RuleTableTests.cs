using Xunit;

namespace OpenCiv1.Tests
{
	public class RuleTableTests
	{
		[Fact]
		public void EveryNationHasALeaderWithFontAndPosition()
		{
			OpenCiv1Game game = TestGame.Game;

			// 16 nationalities (barbarians included) share 14 leader pictures, KING00.PIC to KING13.PIC
			Assert.Equal(16, game.Array_3938_NationalityIDToLeaderID.Length);

			foreach (int leaderID in game.Array_3938_NationalityIDToLeaderID)
			{
				Assert.InRange(leaderID, 0, 13);
				Assert.InRange(leaderID, 0, game.Array_36fa_0_LeaderFontID.Length - 1);
				Assert.InRange(leaderID, 0, game.Array_36fa_10_48.Length - 1);
			}
		}
	}
}
