using SkiaSharp;
using Xunit;

namespace OpenCiv1.Tests
{
	/// <summary>The replacement Earth map (art/MAP.png): which lands can be reached on foot, as on the original's map</summary>
	public class EarthMapTests
	{
		private static HashSet<(int X, int Y)> LandReachedFrom(int startX, int startY, params (int X, int Y)[] closed)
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
						if (next.Y > 0 && next.Y < 49 && !closed.Contains(next) && !sea.Equals(map.GetPixel(next.X * scale, next.Y * scale)) && reached.Add(next))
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
		public void SinaiIsTheOnlyWayFromAfricaToAsia()
		{
			Assert.Contains((46, 26), LandReachedFrom(39, 41));
			Assert.DoesNotContain((46, 26), LandReachedFrom(39, 41, (43, 22), (43, 23)));
		}

		[Fact]
		public void EveryRiverReachesTheSeaAtOnePlace()
		{
			using SKCodec codec = SKCodec.Create(Path.Combine(AppContext.BaseDirectory, "EarthMap.png"))!;
			SKImageInfo info = new(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
			using SKBitmap map = new(info);
			Assert.Equal(SKCodecResult.Success, codec.GetPixels(info, map.GetPixels()));
			int scale = info.Width / 320;
			SKColor river = new(121, 141, 255), sea = new(48, 76, 178);

			IEnumerable<(int X, int Y)> Beside((int X, int Y) at, SKColor colour) =>
				new[] { (X: (at.X + 1) % 80, at.Y), (X: (at.X + 79) % 80, at.Y), (at.X, Y: at.Y + 1), (at.X, Y: at.Y - 1) }
					.Where(p => p.Y is >= 0 and < 50 && colour.Equals(map.GetPixel(p.X * scale, p.Y * scale)));

			HashSet<(int X, int Y)> rivers = new();

			for (int i = 0; i < 80 * 50; i++)
			{
				if (river.Equals(map.GetPixel(i % 80 * scale, i / 80 * scale)))
					rivers.Add((i % 80, i / 80));
			}

			Assert.True(rivers.Count > 100);
			HashSet<(int X, int Y)> reaching = rivers.Where(at => Beside(at, sea).Any()).ToHashSet();
			HashSet<(int X, int Y)> mouths = reaching.ToHashSet();
			Queue<(int X, int Y)> toLeave = new(reaching);

			while (toLeave.TryDequeue(out (int X, int Y) at))
			{
				foreach ((int X, int Y) next in Beside(at, river).Where(reaching.Add))
					toLeave.Enqueue(next);
			}

			Assert.Empty(rivers.Except(reaching));

			// from one mouth up the river there is no way to another
			foreach ((int X, int Y) mouth in mouths)
			{
				HashSet<(int X, int Y)> squares = new() { mouth };
				toLeave.Enqueue(mouth);

				while (toLeave.TryDequeue(out (int X, int Y) at))
				{
					foreach ((int X, int Y) next in Beside(at, river).Where(squares.Add))
						toLeave.Enqueue(next);
				}

				Assert.Equal(new[] { mouth }, squares.Intersect(mouths));
			}
		}

		[Fact]
		public void TheIslandsAreIslands()
		{
			HashSet<(int X, int Y)> australia = LandReachedFrom(75, 41);

			Assert.InRange(australia.Count, 70, 100);
			Assert.Contains((65, 41), australia);
			Assert.DoesNotContain((74, 33), australia);      // New Guinea
			Assert.DoesNotContain((66, 35), australia);      // Java
			Assert.InRange(LandReachedFrom(72, 46).Count, 1, 3);
			Assert.InRange(LandReachedFrom(26, 12).Count, 2, 5);      // Ireland
			Assert.InRange(LandReachedFrom(30, 13).Count, 8, 13);     // Britain
			Assert.InRange(LandReachedFrom(71, 19).Count, 6, 9);      // Honshu, and Hokkaido, Kyushu and Shikoku
			Assert.InRange(LandReachedFrom(72, 14).Count, 2, 4);
			Assert.InRange(LandReachedFrom(69, 21).Count, 1, 3);
			Assert.InRange(LandReachedFrom(71, 21).Count, 1, 2);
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
