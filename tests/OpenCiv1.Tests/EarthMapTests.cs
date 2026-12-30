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

		// the terrain colours of the map: grassland, plains and river
		private static readonly SKColor[] GoodLand = { new(97, 226, 101), new(141, 89, 40), new(121, 141, 255) };

		[Fact]
		public void EveryTribeStartsOnGoodLandAwayFromTheOthers()
		{
			using SKCodec codec = SKCodec.Create(Path.Combine(AppContext.BaseDirectory, "EarthMap.png"))!;
			SKImageInfo info = new(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
			using SKBitmap map = new(info);
			Assert.Equal(SKCodecResult.Success, codec.GetPixels(info, map.GetPixels()));
			int scale = info.Width / 320;

			// (0 and 8 are the barbarians')
			(int X, int Y)[] starts = OpenCiv1Game.ReplacementEarthStarts.Select(start => (start.X, start.Y)).Where(start => start != (0, 0)).ToArray();
			Assert.Equal(14, starts.Length);

			for (int i = 0; i < starts.Length; i++)
			{
				SKColor land = map.GetPixel(starts[i].X * scale, starts[i].Y * scale);
				Assert.True(GoodLand.Any(good => good.Equals(land)), $"The start at {starts[i]} is {land}");

				for (int j = 0; j < i; j++)
					Assert.True(Math.Max(Math.Abs(starts[i].X - starts[j].X), Math.Abs(starts[i].Y - starts[j].Y)) >= 3, $"{starts[i]} is next to {starts[j]}");
			}
		}

		[Fact]
		public void TheAmericasAreJoinedAtPanama()
		{
			// from the Aztecs' home to Brazil and to the south of Argentina
			HashSet<(int X, int Y)> reached = LandReachedFrom(5, 23);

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
