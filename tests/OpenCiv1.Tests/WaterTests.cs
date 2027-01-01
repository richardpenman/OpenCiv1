using OpenCiv1.Graphics;
using SkiaSharp;
using Xunit;

namespace OpenCiv1.Tests
{
	public class WaterTests
	{
		private const int Scale = GBitmap.HiResScale;

		/// <summary>The water marks (see TerrainRenderer.Wet) of a square of map whose pixels have MARK, after DRAW</summary>
		private static uint MarkAfter(uint mark, Action<GBitmap> draw)
		{
			GBitmap screen = new(16, 16);
			uint[] map = new uint[16 * 16 * Scale * Scale];
			Array.Fill(map, ((255 - mark) << 24) | 0x336699);
			screen.SetHiResRegion(0, 0, 16, 16, map);
			draw(screen);

			uint[] shown = new uint[map.Length];
			screen.RenderHiRes(shown, 16 * Scale, 0, 0, true);

			return 255 - (shown[(8 * Scale * 16 * Scale) + (8 * Scale)] >> 24);
		}

		// what is drawn over the sea (a city's name) does not move with it, but is no shore either: 1, not 0
		[Theory]
		[InlineData(127, 1)]
		[InlineData(1, 1)]
		[InlineData(0, 0)]
		[InlineData(128 + 31, 0)]
		public void TheSeaStaysSeaUnderWhatIsDrawnOverIt(uint mark, uint covered)
		{
			uint[] name = new uint[4 * Scale * 4 * Scale];
			Array.Fill(name, 0xffffffff);

			Assert.Equal(mark, MarkAfter(mark, _ => { }));
			Assert.Equal(covered, MarkAfter(mark, screen => screen.DrawHiResOver(7 * Scale, 7 * Scale, 4 * Scale, 4 * Scale, name)));
		}

		// what lies on a square (coal) goes dark with it beside unexplored land, here in the west (0x40)
		[Fact]
		public void WhatLiesOnASquareFadesIntoTheUnexplored()
		{
			GBitmap screen = new(16, 16);
			uint[] white = new uint[16 * 16 * Scale * Scale];
			Array.Fill(white, 0xffffffff);
			screen.SetHiResRegion(0, 0, 16, 16, new uint[white.Length]);
			screen.DrawHiResOver(0, 0, 16 * Scale, 16 * Scale, white);
			screen.FadeHiResSquare(0, 0, 0x40);

			uint[] shown = new uint[white.Length];
			screen.RenderHiRes(shown, 16 * Scale, 0, 0);
			int row = 8 * Scale * 16 * Scale;

			Assert.True((shown[row] & 0xff) < 10);
			Assert.Equal(0xffffffff, shown[row + (15 * Scale)]);
		}

		public static TheoryData<string> Textures()
		{
			TheoryData<string> textures = new();

			foreach (string file in Directory.GetFiles(AppContext.BaseDirectory, "TEX_*.png"))
				textures.Add(Path.GetFileName(file));

			return textures;
		}

		// the pictures of the sea and the land repeat over the map: no line at their edges or half way (they were put together
		// there from four quarters) where the colour jumps, against the lines beside it: a wave drawn across the edge changes
		// those as much. (Pictures that repeat come to 1.3 at most, pieces cut out of them, which do not, to 2.7 at least)
		[Theory]
		[MemberData(nameof(Textures))]
		public void TheGroundHasNoSeams(string file)
		{
			using SKCodec codec = SKCodec.Create(Path.Combine(AppContext.BaseDirectory, file))!;
			SKImageInfo info = new(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
			using SKBitmap picture = new(info);
			Assert.Equal(SKCodecResult.Success, codec.GetPixels(info, picture.GetPixels()));

			const int Piece = 12;
			int size = info.Width;
			double[] across = new double[size], down = new double[size];

			for (int line = 0; line < size; line++)
			{
				int before = (line + size - 1) % size;

				for (int piece = 0; piece < size; piece += Piece)
				{
					int a = 0, d = 0;

					for (int at = piece; at < piece + Piece; at++)
					{
						a += picture.GetPixel(line, at).Green - picture.GetPixel(before, at).Green;
						d += picture.GetPixel(at, line).Green - picture.GetPixel(at, before).Green;
					}

					across[line] += Math.Abs(a);
					down[line] += Math.Abs(d);
				}
			}

			foreach (double[] steps in new[] { across, down })
			{
				foreach (int line in new[] { 0, size / 2 })
				{
					// (at least half a level of the 255: less is not seen)
					double beside = size * 0.5;

					for (int distance = 2; distance <= 6; distance++)
						beside = Math.Max(beside, Math.Max(steps[(line + distance) % size], steps[(line + size - distance) % size]));

					Assert.True(steps[line] < 1.8 * beside, $"{file} has a seam at {line}: {steps[line] / beside:f1} times the lines beside it");
				}
			}
		}
	}
}
