using Avalonia.Media;

namespace OpenCiv1.Graphics
{
	/// <summary>
	/// The colours of the players in a game with more than 7 civilizations. The original's 16 colours have a light and a dark
	/// shade for 8 players only, so such a game takes 20 more entries of the 256-colour palette. Every picture uses its own
	/// colours there: when it is loaded, its pixels in those entries get the nearest of its other colours.
	/// A game of the original's size changes nothing.
	/// </summary>
	public static class PlayerPalette
	{
		private const int First = 44;

		/// <summary>
		/// The cream of the text panels in the replacement pictures, which the menus look for: it stays as it is, and the color
		/// that would have its place is the last one instead
		/// </summary>
		public const int Paper = 48;

		private static readonly Color[] colours =
		{
			Color.FromRgb(0x3e, 0x3e, 0x46), Color.FromRgb(0x18, 0x18, 0x1c), // Germans, charcoal
			Color.FromRgb(0xbb, 0xaa, 0x00),                                  // Egyptians, the dark shade of their yellow
			Color.FromRgb(0xff, 0x8a, 0x00), Color.FromRgb(0xff, 0xea, 0xda), // Indians, orange; the paper
			Color.FromRgb(0x7a, 0x00, 0x14), Color.FromRgb(0x44, 0x00, 0x0a), // Russians, maroon
			Color.FromRgb(0x96, 0x59, 0x2b), Color.FromRgb(0x5a, 0x30, 0x10), // Zulus, brown
			Color.FromRgb(0x0e, 0x8c, 0x96), Color.FromRgb(0x06, 0x52, 0x5a), // Aztecs, teal
			Color.FromRgb(0x0e, 0x7a, 0x3c), Color.FromRgb(0x06, 0x4a, 0x22), // Chinese, jade
			Color.FromRgb(0xff, 0xb0, 0xc4), Color.FromRgb(0xc8, 0x70, 0x8a), // English, pink
			// brighter shades of the dark colours, for texts and lines
			Color.FromRgb(0x9c, 0x9c, 0xac), Color.FromRgb(0xd8, 0x48, 0x68), // Germans, Russians
			Color.FromRgb(0xc8, 0x8c, 0x58), Color.FromRgb(0x2c, 0xb8, 0xc4), // Zulus, Aztecs
			Color.FromRgb(0x30, 0xb8, 0x68),                                  // Chinese
			Color.FromRgb(0xb8, 0x5a, 0x00),                                  // Indians, the dark shade of their orange
		};

		/// <summary>The original's light shades of its 8 players</summary>
		public static readonly byte[] NormalLight = { 12, 15, 10, 9, 14, 11, 13, 7 };

		/// <summary>The original's dark shades of its 8 players</summary>
		public static readonly byte[] NormalDark = { 4, 7, 2, 1, 10, 3, 4, 8 };

		/// <summary>The light shades of the players in a big game: barbarians, Romans, Babylonians, Germans, Egyptians, Americans,
		/// Greeks, Indians, Russians, Zulus, French, Aztecs, Chinese, English and Mongols</summary>
		public static readonly byte[] BigGameLight = { 12, 15, 10, First, 14, 11, 13, First + 3, First + 5, First + 7, 9, First + 9, First + 11, First + 13, 7 };

		/// <summary>The dark shades of the players in a big game</summary>
		public static readonly byte[] BigGameDark = { 4, 7, 2, First + 1, First + 2, 3, 5, First + 20, First + 6, First + 8, 1, First + 10, First + 12, First + 14, 8 };

		/// <summary>The players' colours in a big game for texts and lines: the light shades, or brighter ones for the dark colours</summary>
		public static readonly byte[] BigGameText = { 12, 15, 10, First + 15, 14, 11, 13, First + 3, First + 16, First + 17, 9, First + 18, First + 19, First + 13, 7 };

		/// <summary>The players' colours in a big game for the small squares on maps: brighter shades of the dark colours that hardly
		/// show on land (the Russians' maroon does, and a brighter one is too near the barbarians' red)</summary>
		public static readonly byte[] BigGameMap = { 12, 15, 10, First + 15, 14, 11, 13, First + 3, First + 5, First + 7, 9, First + 18, First + 19, First + 13, 7 };

		/// <summary>
		/// The palette has the colours of a big game
		/// </summary>
		public static bool Active { get; set; }

		private static bool IsReserved(int index) => index >= First && index < First + colours.Length && index != Paper;

		/// <summary>
		/// A colour of the game's own palette
		/// </summary>
		public static Color GetColour(byte index) => (Active && IsReserved(index)) ? colours[index - First] : GBitmapPalette.DefaultPalette[index];

		/// <summary>
		/// Puts the players' colours in a palette that has just been set
		/// </summary>
		public static void Apply(GBitmapPalette palette)
		{
			for (int i = 0; Active && i < colours.Length; i++)
			{
				if (IsReserved(First + i))
					palette[(byte)(First + i)] = colours[i];
			}
		}

		/// <summary>
		/// Puts the players' colours in a palette structure ("M0" block with 18 bit colour values), as a picture or palette file has
		/// </summary>
		public static void Apply(byte[] palette)
		{
			if (!Active || palette.Length < 6 || palette[0] != 0x4d || palette[1] != 0x30)
				return;

			for (int i = 0; i < colours.Length; i++)
			{
				int entry = 6 + ((First + i - palette[4]) * 3);

				if (IsReserved(First + i) && First + i >= palette[4] && entry + 2 < palette.Length)
				{
					Color colour = GBitmap.ColorToColor18(colours[i]);

					palette[entry] = colour.R;
					palette[entry + 1] = colour.G;
					palette[entry + 2] = colour.B;
				}
			}
		}

		/// <summary>
		/// For each palette entry of a picture the entry to use instead: itself, or for a reserved one the nearest other colour
		/// that no screen changes while it is shown (such as the colours of the moving water)
		/// </summary>
		public static byte[] Replacements(GBitmapPalette palette)
		{
			byte[] replacements = new byte[256];

			for (int i = 0; i < 256; i++)
			{
				replacements[i] = (byte)i;

				if (!IsReserved(i))
					continue;

				Color colour = palette[(byte)i];
				int best = int.MaxValue;

				for (int j = 1; j < 256; j++)
				{
					if (IsReserved(j) || (j >= 64 && j < 80) || (j >= 96 && j < 160) || (j >= 192 && j < 240))
						continue;

					Color other = palette[(byte)j];
					int red = colour.R - other.R, green = colour.G - other.G, blue = colour.B - other.B;
					int distance = (3 * red * red) + (4 * green * green) + (2 * blue * blue);

					if (distance < best)
					{
						best = distance;
						replacements[i] = (byte)j;
					}
				}
			}

			return replacements;
		}
	}
}
