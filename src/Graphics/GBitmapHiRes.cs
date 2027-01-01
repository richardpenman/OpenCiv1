namespace OpenCiv1.Graphics
{
	/// <summary>
	/// Optional high resolution layer of a bitmap.
	/// Each low resolution (palette) pixel owns a HiResScale x HiResScale block of 32-bit ARGB pixels.
	/// The block is used for display only while the low resolution pixel has not been redrawn
	/// by any other drawing operation (text, lines, fills, color replacement...).
	/// Game logic keeps working on the low resolution palette pixels.
	/// </summary>
	public partial class GBitmap
	{
		public const int HiResScale = 4;

		// ARGB pixels, (Width * HiResScale) x (Height * HiResScale), null if the bitmap has no high resolution data
		private uint[]? aHiPixels;

		// one flag per low resolution pixel: true if its high resolution block is valid
		private bool[]? aHiValid;

		// which valid blocks are the painted map (set where the map painter puts its squares, cleared where anything else
		// is drawn over them; a sprite on top, as a unit, keeps the map under it): the browser's page tilts these only
		private bool[]? aHiMap;

		// how much each high resolution pixel is water (0 - 255), from the map painter; null until there is any.
		// Cleared where anything else is drawn over; the browser's page moves the water by it.
		private byte[]? aHiWet;

		public bool HasHiRes
		{
			get => this.aHiPixels != null;
		}

		internal uint[]? HiPixels
		{
			get => this.aHiPixels;
		}

		internal bool[]? HiValid
		{
			get => this.aHiValid;
		}

		public int HiWidth
		{
			get => this.iWidth * HiResScale;
		}

		public int HiHeight
		{
			get => this.iHeight * HiResScale;
		}

		/// <summary>
		/// Sets the whole high resolution layer. Pixels must be (Width * HiResScale) x (Height * HiResScale) ARGB values.
		/// </summary>
		public void SetHiResPixels(uint[] pixels)
		{
			if (pixels.Length != this.HiWidth * this.HiHeight)
				throw new ArgumentException("High resolution pixel array has a wrong size", nameof(pixels));

			this.aHiPixels = pixels;
			this.aHiValid = new bool[this.iWidth * this.iHeight];
			this.aHiMap = new bool[this.iWidth * this.iHeight];
			this.aHiWet = null;
			Array.Fill(this.aHiValid, true);
			this.bModified = true;
		}

		/// <summary>
		/// Replaces the high resolution blocks of a rectangle (in low resolution pixels) with the given pixels of the map,
		/// (width * HiResScale) x (height * HiResScale) of them, opaque: their alpha byte is how much each is water
		/// (255 none, see TerrainRenderer.Wet), kept apart. The low resolution pixels are not changed.
		/// </summary>
		public void SetHiResRegion(int x, int y, int width, int height, uint[] pixels)
		{
			EnsureHiRes();

			int hiWidth = this.HiWidth;
			int regionHiWidth = width * HiResScale;

			for (int j = 0; j < height; j++)
			{
				int ly = y + j;

				if (ly < 0 || ly >= this.iHeight)
					continue;

				for (int i = 0; i < width; i++)
				{
					int lx = x + i;

					if (lx < 0 || lx >= this.iWidth)
						continue;

					for (int k = 0; k < HiResScale; k++)
					{
						int from = (((j * HiResScale) + k) * regionHiWidth) + (i * HiResScale);
						int to = (((ly * HiResScale) + k) * hiWidth) + (lx * HiResScale);

						for (int l = 0; l < HiResScale; l++)
						{
							uint pixel = pixels[from + l];
							this.aHiPixels![to + l] = pixel | 0xff000000;
							SetWet(to + l, 255 - (pixel >> 24));
						}
					}

					this.aHiValid![(ly * this.iWidth) + lx] = true;
					this.aHiMap![(ly * this.iWidth) + lx] = true;
				}
			}

			this.bModified = true;
		}

		/// <summary>
		/// What a rectangle (in low resolution pixels, inside the bitmap) shows, block after block of HiResScale x HiResScale
		/// pixels; the alpha byte is how much each is water, as in SetHiResRegion
		/// </summary>
		public uint[] ReadHiResBlocks(GRectangle rect)
		{
			uint[] result = new uint[rect.Width * rect.Height * HiResScale * HiResScale];
			int to = 0;

			for (int y = rect.Y; y < rect.Y + rect.Height; y++)
			{
				for (int x = rect.X; x < rect.X + rect.Width; x++)
				{
					int index = (y * this.iWidth) + x;
					uint under = PaletteArgb(this.aPixels[index]);
					bool valid = this.aHiValid != null && this.aHiValid[index];

					for (int i = 0; i < HiResScale * HiResScale; i++)
					{
						int from = (((y * HiResScale) + (i / HiResScale)) * this.HiWidth) + (x * HiResScale) + (i % HiResScale);
						uint wet = valid ? this.aHiWet?[from] ?? (byte)0 : (byte)0;

						result[to++] = ((255 - wet) << 24) | ((valid ? BlendOver(this.aHiPixels![from], under) : under) & 0xffffff);
					}
				}
			}

			return result;
		}

		/// <summary>
		/// Writes one block of the map (see ReadHiResBlocks) over the low resolution pixel at x, y, which is not changed
		/// </summary>
		public void WriteHiResBlock(int x, int y, uint[] pixels) => SetHiResRegion(x, y, 1, 1, pixels);

		/// <summary>
		/// Darkens the high resolution blocks of a rectangle (in low resolution pixels): light holds the light on each
		/// high resolution pixel (see TerrainRenderer.LightOf)
		/// </summary>
		public void DimHiResRegion(int x, int y, int width, int height, float[] light)
		{
			ChangeHiResRegion(x, y, width, height, (pixel, i, j) => TerrainRenderer.Dim(pixel, light[(j * width * HiResScale) + i]));
		}

		/// <summary>
		/// Fades the map square at x, y (in low resolution pixels) to black towards its unexplored neighbours
		/// (a bit each, see TerrainRenderer.FadeToUnexplored)
		/// </summary>
		public void FadeHiResSquare(int x, int y, int unexplored)
		{
			if (unexplored != 0)
				ChangeHiResRegion(x, y, 16, 16, (pixel, i, j) => TerrainRenderer.FadeToUnexplored(pixel, unexplored, i, j));
		}

		/// <summary>
		/// Changes each high resolution pixel of a rectangle (in low resolution pixels) that has one: change gets it, with its water
		/// mark in the alpha byte as in SetHiResRegion, and where it is in the rectangle
		/// </summary>
		private void ChangeHiResRegion(int x, int y, int width, int height, Func<uint, int, int, uint> change)
		{
			if (this.aHiPixels == null || this.aHiValid == null)
				return;

			int hiWidth = this.HiWidth;
			int regionHiWidth = width * HiResScale;

			for (int j = 0; j < height * HiResScale; j++)
			{
				int ly = y + (j / HiResScale);

				if (ly < 0 || ly >= this.iHeight)
					continue;

				for (int i = 0; i < regionHiWidth; i++)
				{
					int lx = x + (i / HiResScale);

					if (lx < 0 || lx >= this.iWidth || !this.aHiValid[(ly * this.iWidth) + lx])
						continue;

					int to = (((y * HiResScale) + j) * hiWidth) + (x * HiResScale) + i;
					uint wet = this.aHiWet?[to] ?? (byte)0;
					uint changed = change(((255 - wet) << 24) | (this.aHiPixels[to] & 0xffffff), i, j);
					this.aHiPixels[to] = changed | 0xff000000;
					SetWet(to, 255 - (changed >> 24));
				}
			}

			this.bModified = true;
		}

		/// <summary>
		/// Puts new pixels where the old ones still show: a pixel drawn over since (a unit, a city, a window), or a block
		/// the palette screen has taken back, is left as it is
		/// </summary>
		public void ReplaceHiResRegion(int x, int y, int width, int height, uint[] oldPixels, uint[] newPixels)
		{
			if (this.aHiPixels == null || this.aHiValid == null)
				return;

			int hiWidth = this.HiWidth;
			int regionHiWidth = width * HiResScale;
			bool changed = false;

			for (int j = 0; j < height; j++)
			{
				int ly = y + j;

				if (ly < 0 || ly >= this.iHeight)
					continue;

				for (int i = 0; i < width; i++)
				{
					int lx = x + i;

					if (lx < 0 || lx >= this.iWidth || !this.aHiValid[(ly * this.iWidth) + lx])
						continue;

					for (int k = 0; k < HiResScale; k++)
					{
						for (int l = 0; l < HiResScale; l++)
						{
							int from = (((j * HiResScale) + k) * regionHiWidth) + (i * HiResScale) + l;
							int to = (((ly * HiResScale) + k) * hiWidth) + (lx * HiResScale) + l;

							if (this.aHiPixels[to] == (oldPixels[from] | 0xff000000) && oldPixels[from] != newPixels[from])
							{
								this.aHiPixels[to] = newPixels[from] | 0xff000000;
								SetWet(to, 255 - (newPixels[from] >> 24));
								changed = true;
							}
						}
					}
				}
			}

			if (changed)
				this.bModified = true;
		}

		/// <summary>
		/// Draws ARGB pixels over the high resolution layer at a high resolution position (x, y in high resolution pixels),
		/// blending by their alpha. A low resolution pixel without a valid block gets one in its own colour first.
		/// </summary>
		public void DrawHiResOver(int x, int y, int width, int height, uint[] pixels)
		{
			EnsureHiRes();

			int hiWidth = this.HiWidth;

			for (int j = 0; j < height; j++)
			{
				int hy = y + j;

				if (hy < 0 || hy >= this.HiHeight)
					continue;

				for (int i = 0; i < width; i++)
				{
					int hx = x + i;
					uint pixel = pixels[(j * width) + i];

					if (hx < 0 || hx >= hiWidth || (pixel >> 24) == 0)
						continue;

					int low = ((hy / HiResScale) * this.iWidth) + (hx / HiResScale);

					if (!this.aHiValid![low])
					{
						uint colour = PaletteArgb(this.aPixels[low]);
						int blockX = (hx / HiResScale) * HiResScale;
						int blockY = (hy / HiResScale) * HiResScale;

						for (int k = 0; k < HiResScale; k++)
						{
							Array.Fill(this.aHiPixels!, colour, ((blockY + k) * hiWidth) + blockX, HiResScale);

							if (this.aHiWet != null)
								Array.Fill(this.aHiWet, (byte)0, ((blockY + k) * hiWidth) + blockX, HiResScale);
						}

						this.aHiValid[low] = true;
					}

					int to = (hy * hiWidth) + hx;
					this.aHiPixels![to] = BlendOver(pixel, this.aHiPixels[to]);
					CoverWater(to);
				}
			}

			this.bModified = true;
		}

		/// <summary>
		/// Sets how much a high resolution pixel is water (the array is made when the first water comes)
		/// </summary>
		private void SetWet(int index, uint wet)
		{
			if (this.aHiWet == null)
			{
				if (wet == 0)
					return;

				this.aHiWet = new byte[this.HiWidth * this.HiHeight];
			}

			this.aHiWet[index] = (byte)wet;
		}

		/// <summary>
		/// Something is drawn over a high resolution pixel: the water there no longer moves, but the sea stays marked as sea
		/// (a mark of 1, see TerrainRenderer.Wet), so its surf does not take a ship, a fish or a city's name for a shore
		/// </summary>
		private void CoverWater(int index)
		{
			if (this.aHiWet != null)
				this.aHiWet[index] = (this.aHiWet[index] is > 0 and < 128) ? (byte)1 : (byte)0;
		}

		public void ClearHiRes()
		{
			this.aHiPixels = null;
			this.aHiValid = null;
			this.aHiMap = null;
			this.aHiWet = null;
			this.bModified = true;
		}

		private void EnsureHiRes()
		{
			if (this.aHiPixels == null)
			{
				this.aHiPixels = new uint[this.HiWidth * this.HiHeight];
				this.aHiValid = new bool[this.iWidth * this.iHeight];
				this.aHiMap = new bool[this.iWidth * this.iHeight];
			}
		}

		private void InvalidateHi(int pixelIndex)
		{
			if (this.aHiValid != null)
			{
				this.aHiValid[pixelIndex] = false;
				this.aHiMap![pixelIndex] = false;
			}
		}

		/// <summary>
		/// Replaces the exact color of a palette entry inside the valid high resolution blocks of the rectangle.
		/// Used when sprites are recolored (for example unit boxes in player colors), so the recolored
		/// blocks keep their high resolution detail instead of showing the old color at their edges.
		/// </summary>
		private void ReplaceHiColor(GRectangle rect, byte oldColorIndex, byte newColorIndex)
		{
			if (this.aHiPixels == null || this.aHiValid == null)
				return;

			uint oldColor = PaletteArgb(oldColorIndex) & 0xffffff;
			uint newColor = PaletteArgb(newColorIndex) & 0xffffff;

			if (oldColor == newColor)
				return;

			int scale = HiResScale;
			int hiWidth = this.HiWidth;

			for (int y = rect.Y; y < rect.Bottom; y++)
			{
				for (int x = rect.X; x < rect.Right; x++)
				{
					if (!this.aHiValid[(y * this.iWidth) + x])
						continue;

					for (int i = 0; i < scale; i++)
					{
						int index = (((y * scale) + i) * hiWidth) + (x * scale);

						for (int j = 0; j < scale; j++, index++)
						{
							uint pixel = this.aHiPixels[index];

							if ((pixel >> 24) != 0 && IsNearColor(pixel, oldColor))
							{
								this.aHiPixels[index] = (pixel & 0xff000000) | newColor;
							}
						}
					}
				}
			}
		}

		/// <summary>
		/// The same colour as a palette entry, give or take a few steps: artwork drawn for one palette (the original's
		/// SP257.PAL, whose 6-bit values round differently) still recolours with the other (the built-in palette)
		/// </summary>
		private static bool IsNearColor(uint pixel, uint color)
		{
			const int Tolerance = 6;

			return Math.Abs((int)((pixel >> 16) & 0xff) - (int)((color >> 16) & 0xff)) <= Tolerance &&
				Math.Abs((int)((pixel >> 8) & 0xff) - (int)((color >> 8) & 0xff)) <= Tolerance &&
				Math.Abs((int)(pixel & 0xff) - (int)(color & 0xff)) <= Tolerance;
		}

		private void InvalidateHi(GRectangle rect)
		{
			if (this.aHiValid != null)
			{
				for (int y = rect.Y; y < rect.Bottom; y++)
				{
					Array.Fill(this.aHiValid, false, (y * this.iWidth) + rect.X, rect.Width);
					Array.Fill(this.aHiMap!, false, (y * this.iWidth) + rect.X, rect.Width);
				}
			}
		}

		/// <summary>
		/// Returns the ARGB color of the palette entry, fully opaque.
		/// </summary>
		internal uint PaletteArgb(byte colorIndex)
		{
			Avalonia.Media.Color color = this.oPalette[colorIndex];

			return 0xff000000 | ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
		}

		/// <summary>
		/// Alpha blends top over bottom, result is opaque if bottom is opaque.
		/// </summary>
		internal static uint BlendOver(uint top, uint bottom)
		{
			uint alpha = top >> 24;

			if (alpha == 0xff)
				return top;

			if (alpha == 0)
				return bottom;

			uint inverse = 255 - alpha;
			uint r = ((((top >> 16) & 0xff) * alpha) + (((bottom >> 16) & 0xff) * inverse)) / 255;
			uint g = ((((top >> 8) & 0xff) * alpha) + (((bottom >> 8) & 0xff) * inverse)) / 255;
			uint b = (((top & 0xff) * alpha) + ((bottom & 0xff) * inverse)) / 255;
			uint a = alpha + (((bottom >> 24) * inverse) / 255);

			return (a << 24) | (r << 16) | (g << 8) | b;
		}

		/// <summary>
		/// Called by DrawBitmap for every copied low resolution pixel, before the low resolution pixel is written.
		/// </summary>
		private void CopyHiBlock(GBitmap src, int srcX, int srcY, int dstX, int dstY, bool transparent)
		{
			int srcIndex = (srcY * src.iWidth) + srcX;
			int dstIndex = (dstY * this.iWidth) + dstX;
			bool srcValid = src.aHiValid != null && src.aHiValid[srcIndex];
			byte srcColor = src.aPixels[srcIndex];

			if (!srcValid)
			{
				// plain low resolution copy, the destination block is no longer valid (unless nothing is copied)
				if (!transparent || srcColor != 0)
				{
					InvalidateHi(dstIndex);
				}

				return;
			}

			EnsureHiRes();

			int srcHiWidth = src.iWidth * HiResScale;
			int dstHiWidth = this.iWidth * HiResScale;
			int srcHi0 = (srcY * HiResScale * srcHiWidth) + (srcX * HiResScale);
			int dstHi0 = (dstY * HiResScale * dstHiWidth) + (dstX * HiResScale);
			uint[] srcHi = src.aHiPixels!;
			uint[] dstHi = this.aHiPixels!;

			if (!transparent)
			{
				this.aHiMap![dstIndex] = src.aHiMap != null && src.aHiMap[srcIndex];

				// exact copy, keeps alpha so that the block can later be drawn transparently (and the water with it)
				for (int i = 0; i < HiResScale; i++)
				{
					Array.Copy(srcHi, srcHi0 + (i * srcHiWidth), dstHi, dstHi0 + (i * dstHiWidth), HiResScale);

					if (src.aHiWet != null)
					{
						this.aHiWet ??= new byte[this.HiWidth * this.HiHeight];
						Array.Copy(src.aHiWet, srcHi0 + (i * srcHiWidth), this.aHiWet, dstHi0 + (i * dstHiWidth), HiResScale);
					}
					else if (this.aHiWet != null)
					{
						Array.Fill(this.aHiWet, (byte)0, dstHi0 + (i * dstHiWidth), HiResScale);
					}
				}
			}
			else
			{
				// composite over what is currently visible at the destination (the map under it stays the map)
				bool dstValid = this.aHiValid![dstIndex];
				this.aHiMap![dstIndex] = dstValid && this.aHiMap[dstIndex];
				uint under = PaletteArgb(this.aPixels[dstIndex]);

				for (int i = 0; i < HiResScale; i++)
				{
					int s = srcHi0 + (i * srcHiWidth);
					int d = dstHi0 + (i * dstHiWidth);

					for (int j = 0; j < HiResScale; j++)
					{
						uint bottom = dstValid ? BlendOver(dstHi[d + j], under) : under;
						dstHi[d + j] = BlendOver(srcHi[s + j], bottom);

						// drawn over (a unit): no longer water that moves
						if (this.aHiWet != null && !dstValid)
							this.aHiWet[d + j] = 0;
						else if ((srcHi[s + j] >> 24) != 0)
							CoverWater(d + j);
					}
				}
			}

			this.aHiValid![dstIndex] = true;
		}

		/// <summary>
		/// Which pixels show the painted map (255) and which anything else (0), one byte each, row by row: the browser's
		/// page tilts the map's only (see aHiMap)
		/// </summary>
		public void CopyMapMask(Span<byte> target)
		{
			for (int i = 0; i < this.iWidth * this.iHeight; i++)
			{
				target[i] = (byte)((this.aHiValid != null && this.aHiValid[i] && this.aHiMap![i]) ? 255 : 0);
			}
		}

		/// <summary>
		/// How bright the palette is compared to the game's own, 0 to 256: the middle one of what its first 16 colors, which
		/// every screen has in common, still have of their brightness
		/// </summary>
		private uint PaletteLight()
		{
			Span<int> lights = stackalloc int[15];
			int count = 0;

			for (int i = 1; i < 16; i++)
			{
				Avalonia.Media.Color full = GBitmapPalette.DefaultPalette[i];
				Avalonia.Media.Color now = this.oPalette[(byte)i];
				int brightness = full.R + full.G + full.B;

				if (brightness > 120)
					lights[count++] = (now.R + now.G + now.B) * 256 / brightness;
			}

			lights = lights.Slice(0, count);
			lights.Sort();
			int light = lights[count / 2];

			return (uint)((light > 245) ? 256 : light);
		}

		private static uint Darken(uint color, uint light)
		{
			return (color & 0xff000000) | ((((color >> 16) & 0xff) * light / 256) << 16) | ((((color >> 8) & 0xff) * light / 256) << 8) | ((color & 0xff) * light / 256);
		}

		/// <summary>
		/// Writes this bitmap, scaled by HiResScale, to a 32-bit BGRA frame buffer row by row.
		/// Pixels with a valid high resolution block show that block over their palette color,
		/// all other pixels are drawn as HiResScale x HiResScale blocks of their palette color.
		/// </summary>
		/// <param name="water">the water mark in the alpha byte (255 none, less for more; for the browser's page, which moves
		/// the water), otherwise opaque</param>
		public void RenderHiRes(Span<uint> target, int targetStride, int targetX, int targetY, bool water = false)
		{
			byte[]? wet = water ? this.aHiWet : null;

			int hiWidth = this.HiWidth;
			uint[] palette = new uint[256];

			for (int i = 0; i < 256; i++)
			{
				palette[i] = PaletteArgb((byte)i);
			}

			// while the palette fades to black or back, the painted pixels fade with it
			uint light = PaletteLight();

			// a wide screen that does not show the map: its first 320 columns, between black bars
			int offset = this.PresentOffset;
			int shown = (offset > 0) ? 320 : this.iWidth;

			if (offset > 0)
			{
				for (int y = 0; y < this.iHeight * HiResScale; y++)
				{
					int row = ((targetY + y) * targetStride) + targetX;
					target.Slice(row, offset * HiResScale).Fill(0xff000000);
					target.Slice(row + ((offset + shown) * HiResScale), (this.iWidth - offset - shown) * HiResScale).Fill(0xff000000);
				}
			}

			for (int y = 0; y < this.iHeight; y++)
			{
				for (int x = 0; x < shown; x++)
				{
					int index = (y * this.iWidth) + x;
					uint baseColor = palette[this.aPixels[index]];
					bool valid = this.aHiValid != null && this.aHiValid[index];

					for (int i = 0; i < HiResScale; i++)
					{
						int t = ((targetY + (y * HiResScale) + i) * targetStride) + targetX + ((x + offset) * HiResScale);
						int s = ((y * HiResScale) + i) * hiWidth + (x * HiResScale);

						for (int j = 0; j < HiResScale; j++)
						{
							uint pixel = valid ? BlendOver((light < 256) ? Darken(this.aHiPixels![s + j], light) : this.aHiPixels![s + j], baseColor) : baseColor;

							if (valid && wet != null && wet[s + j] != 0)
								pixel = (pixel & 0xffffff) | ((uint)(255 - wet[s + j]) << 24);

							target[t + j] = pixel;
						}
					}
				}
			}
		}
	}
}
