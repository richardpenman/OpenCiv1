using SkiaSharp;
using Xunit;

namespace OpenCiv1.Tests
{
	/// <summary>The replacement pictures of the map's symbols (art/SP257.png): none may be missing, the player couldn't see it</summary>
	public class MapSymbolTests
	{
		[Theory]
		[InlineData("pollution", 96, 32)]
		[InlineData("fortress", 224, 112)]
		[InlineData("tribe's huts", 240, 112)]
		[InlineData("oasis", 0, 112)]
		[InlineData("coal", 64, 112)]
		[InlineData("gold", 80, 112)]
		[InlineData("fish", 160, 112)]
		public void TheSymbolHasAPicture(string name, int left, int top)
		{
			using SKCodec codec = SKCodec.Create(Path.Combine(AppContext.BaseDirectory, "MapSymbols.png"))!;
			SKImageInfo info = new(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
			using SKBitmap sheet = new(info);
			Assert.Equal(SKCodecResult.Success, codec.GetPixels(info, sheet.GetPixels()));

			// (within the frame between the sheet's squares)
			int scale = info.Width / 320;
			int seen = 0;

			for (int i = 2 * scale; i < 14 * scale; i++)
			{
				for (int j = 2 * scale; j < 14 * scale; j++)
				{
					if (sheet.GetPixel((left * scale) + i, (top * scale) + j).Alpha > 128)
						seen++;
				}
			}

			Assert.True(seen > 12 * scale * scale, $"the {name} on the map would be invisible: {seen} pixels");
		}
	}
}
