using OpenCiv1.Graphics;
using Xunit;

namespace OpenCiv1.Tests
{
	/// <summary>The light on the painted map with the fog of war, and how it changes while a unit walks.</summary>
	public class LightTests
	{
		private const int Side = 16 * GBitmap.HiResScale;

		/// <summary>The soft edge is in the unseen square: full light beside a seen neighbour, low light away from it.</summary>
		[Fact]
		public void AnUnseenSquareIsLightOnlyBesideASeenOne()
		{
			// 1: seen to the north
			float[] light = TerrainRenderer.LightOf(1);

			Assert.True(light[Side / 2] > 0.95f);
			Assert.True(light[((Side - 1) * Side) + (Side / 2)] < 0.6f);
			Assert.All(TerrainRenderer.LightOf(0), value => Assert.True(value < 0.6f));
		}

		/// <summary>Every square that changes does so little by little, none at once.</summary>
		[Fact]
		public void TheWholeRegionFadesTogether()
		{
			GBitmap screen = new(32, 16);
			screen.SetHiResRegion(0, 0, 32, 16, Enumerable.Repeat(0xff646464u, 2 * Side * Side).ToArray());
			HiResFade fade = new(screen, new GRectangle(0, 0, 32, 16));

			screen.SetHiResRegion(0, 0, 32, 16, Enumerable.Repeat(0xff323232u, 2 * Side * Side).ToArray());
			fade.EndsWith(screen);
			Assert.True(fade.ChangesAnything);

			fade.Draw(screen, 0);
			Assert.All(screen.ReadHiResBlocks(new GRectangle(0, 0, 32, 16)), pixel => Assert.Equal(0x64u, pixel & 0xff));

			fade.Draw(screen, 0.5f);
			Assert.All(screen.ReadHiResBlocks(new GRectangle(0, 0, 32, 16)), pixel => Assert.Equal(0x4bu, pixel & 0xff));
		}
	}
}
