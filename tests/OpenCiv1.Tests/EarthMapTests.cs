using SkiaSharp;
using Xunit;

namespace OpenCiv1.Tests
{
	/// <summary>The replacement Earth map (art/MAP.png): which lands can be reached on foot, as on the original's map</summary>
	public class EarthMapTests
	{
		private static HashSet<(int X, int Y)> LandReachedFrom(int startX, int startY)
		{
			using SKCodec codec = SKCodec.Create(Path.Combine(AppContext.BaseDirectory, "EarthMap.png"))!;
			SKImageInfo info = new(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
			using SKBitmap map = new(info);
			Assert.Equal(SKCodecResult.Success, codec.GetPixels(info, map.GetPixels()));

			// (the picture is 320 x 200 or a multiple of it, with the terrain in its first 80 x 50 squares)
			int scale = info.Width / 320;
			SKColor sea = map.GetPixel(25 * scale, 40 * scale);
			HashSet<(int X, int Y)> reached = new() { (startX, startY) };
			Queue<(int X, int Y)> toLeave = new(reached);
			Assert.False(sea.Equals(map.GetPixel(startX * scale, startY * scale)));

			while (toLeave.TryDequeue(out (int X, int Y) square))
			{
				for (int i = -1; i <= 1; i++)
				{
					for (int j = -1; j <= 1; j++)
					{
						(int X, int Y) next = ((square.X + i + 80) % 80, square.Y + j);

						// (nobody walks over the poles)
						if (next.Y > 0 && next.Y < 49 && !sea.Equals(map.GetPixel(next.X * scale, next.Y * scale)) && reached.Add(next))
							toLeave.Enqueue(next);
					}
				}
			}

			return reached;
		}

		[Fact]
		public void TheAmericasAreJoinedAtPanama()
		{
			// from the Aztecs' home to Brazil and to the south of Argentina
			HashSet<(int X, int Y)> reached = LandReachedFrom(5, 26);

			Assert.Contains((15, 35), reached);
			Assert.Contains((13, 47), reached);
			Assert.Contains((9, 17), reached);
		}

		[Fact]
		public void AfricaEuropeAndAsiaAreJoined()
		{
			HashSet<(int X, int Y)> reached = LandReachedFrom(39, 41);

			Assert.Contains((33, 16), reached);
			Assert.Contains((57, 25), reached);
			Assert.Contains((66, 19), reached);
			Assert.DoesNotContain((15, 35), reached);
			Assert.DoesNotContain((68, 41), reached);
		}
	}
}
