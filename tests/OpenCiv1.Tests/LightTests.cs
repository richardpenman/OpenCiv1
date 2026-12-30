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
			GBitmap screen = new(32, 16), after = new(32, 16);
			screen.SetHiResRegion(0, 0, 32, 16, Enumerable.Repeat(0xff646464u, 2 * Side * Side).ToArray());
			after.SetHiResRegion(0, 0, 32, 16, Enumerable.Repeat(0xff323232u, 2 * Side * Side).ToArray());

			HiResFade fade = new();
			fade.Add(screen, after, new GRectangle(0, 0, 16, 16));
			fade.Add(screen, after, new GRectangle(16, 0, 16, 16));
			Assert.True(fade.ChangesAnything);

			fade.Draw(screen, 0);
			Assert.All(screen.ReadHiResBlocks(new GRectangle(0, 0, 32, 16)), pixel => Assert.Equal(0x64u, pixel & 0xff));

			fade.Draw(screen, 0.5f);
			Assert.All(screen.ReadHiResBlocks(new GRectangle(0, 0, 32, 16)), pixel => Assert.Equal(0x4bu, pixel & 0xff));
		}

		/// <summary>The effect that shows the finished palace brings the painting, not only its 256 colour version.</summary>
		[Fact]
		public void TheDissolveKeepsThePainting()
		{
			OpenCiv1Game game = new(null!);
			game.Graphics.AllocateScreen(1);
			GBitmap from = game.Graphics.Screens.GetValueByKey(1);
			GRectangle part = new(40, 50, 4, 4);
			uint[] painting = Enumerable.Range(0, 16 * GBitmap.HiResScale * GBitmap.HiResScale).Select(i => 0xff000000u | (uint)(i * 257)).ToArray();

			from.SetHiResRegion(part.X, part.Y, part.Width, part.Height, painting);
			uint[] wanted = from.ReadHiResBlocks(part);
			Assert.NotEqual(wanted, game.Graphics.Screens.GetValueByKey(0).ReadHiResBlocks(part));
			game.Graphics.F0_VGA_06b7_DrawScreenToScreen0WithEffect(1);

			Assert.Equal(wanted, game.Graphics.Screens.GetValueByKey(0).ReadHiResBlocks(part));
		}
	}
}
