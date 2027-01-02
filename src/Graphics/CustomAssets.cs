using Avalonia.Media;
using SkiaSharp;

namespace OpenCiv1.Graphics
{
	/// <summary>
	/// Replaces original .PIC images with custom PNG artwork.
	/// If a file named like the original image (for example LOGO.png) exists in one of the
	/// custom asset folders, it is scaled to the size of the original image and dithered
	/// to the original image palette, so palette effects and UI colors keep working.
	/// Only palette indexes that the original image itself uses are used for the replacement.
	/// </summary>
	public static class CustomAssets
	{
		public const string FolderName = "CustomAssets";

		private static bool _enabled = Environment.GetEnvironmentVariable("OPENCIV1_NO_CUSTOM_ASSETS") == null;

		public static bool Enabled
		{
			get => _enabled;
			set => _enabled = value;
		}

		/// <summary>
		/// Folders searched in order: user override folder, then folder next to the executable.
		/// </summary>
		public static IEnumerable<string> Folders
		{
			get
			{
				yield return Path.Combine(OpenCiv1Game.MainPath, FolderName);
				yield return Path.Combine(AppContext.BaseDirectory, FolderName);
			}
		}

		/// <summary>
		/// Loads a texture of the custom artwork (for example TEX_GRASSLAND.png) as ARGB pixels,
		/// or returns null if it is missing or custom artwork is turned off.
		/// </summary>
		public static uint[]? LoadTexture(string name, out int width, out int height)
		{
			width = 0;
			height = 0;
			string? path = _enabled ? FindReplacement(name + ".PIC") : null;

			if (path == null)
				return null;

			using SKBitmap? bitmap = DecodeUnpremultiplied(path);

			if (bitmap == null)
				return null;

			width = bitmap.Width;
			height = bitmap.Height;
			byte[] bytes = PixelBytes(bitmap);
			uint[] pixels = new uint[width * height];

			for (int i = 0, j = 0; i < pixels.Length; i++, j += 4)
			{
				pixels[i] = ((uint)bytes[j + 3] << 24) | ((uint)bytes[j] << 16) | ((uint)bytes[j + 1] << 8) | bytes[j + 2];
			}

			return pixels;
		}

		public static string? FindReplacement(string picPath)
		{
			string name = Path.GetFileNameWithoutExtension(picPath).ToUpperInvariant();

			foreach (string folder in Folders)
			{
				string candidate = Path.Combine(folder, $"{name}.png");

				if (File.Exists(candidate))
				{
					return candidate;
				}
			}

			return null;
		}

		private static SKBitmap? DecodeUnpremultiplied(string path)
		{
			using SKCodec? codec = SKCodec.Create(path);

			if (codec == null)
			{
				return null;
			}

			SKImageInfo info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
			SKBitmap bitmap = new SKBitmap(info);

			if (codec.GetPixels(info, bitmap.GetPixels()) != SKCodecResult.Success)
			{
				bitmap.Dispose();
				return null;
			}

			return bitmap;
		}

		private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, SKBitmap> prefetched = new();

		/// <summary>
		/// Decodes the custom artwork of the given images on a worker thread, so that loading them later is quicker
		/// (decoding a large PNG takes most of a second in the browser). The decoded pictures are kept.
		/// </summary>
		public static void Prefetch(params string[] picPaths)
		{
			if (!_enabled)
				return;

			string[] paths = picPaths.Where(HasReplacement).Select(FindReplacement).OfType<string>().Distinct().Where(path => !prefetched.ContainsKey(path)).ToArray();

			if (paths.Length == 0)
				return;

			Thread worker = new Thread(() =>
			{
				foreach (string path in paths)
				{
					try
					{
						SKBitmap? bitmap = DecodeUnpremultiplied(path);

						if (bitmap != null && !prefetched.TryAdd(path, bitmap))
						{
							bitmap.Dispose();
						}
					}
					catch (Exception)
					{
						// it is only a head start: the picture is decoded again when it is loaded
					}
				}
			})
			{
				Name = "OpenCiv1 picture prefetch",
				IsBackground = true
			};
			worker.Start();
		}

		/// <summary>
		/// True if the given original image (for example TER257.PIC) is replaced by custom artwork.
		/// </summary>
		private static bool _replaceOriginals = Environment.GetEnvironmentVariable("OPENCIV1_REPLACE_ORIGINALS") != null;

		/// <summary>
		/// If false (the default), the original game's picture is shown when its file is there, and custom artwork only
		/// stands in for missing pictures. If true (OPENCIV1_REPLACE_ORIGINALS), custom artwork is drawn over the originals.
		/// </summary>
		public static bool ReplaceOriginals
		{
			get => _replaceOriginals;
			set => _replaceOriginals = value;
		}

		/// <summary>
		/// True if custom artwork is shown in place of this picture: the artwork is there, and the original picture is
		/// missing (or ReplaceOriginals is set). A name without a folder is looked for in the game's folder.
		/// </summary>
		public static bool HasReplacement(string picPath)
		{
			if (!_enabled || FindReplacement(picPath) == null)
				return false;

			string originalPath = Path.IsPathRooted(picPath) ? picPath : OriginalFiles.PathOf(picPath);

			return _replaceOriginals || !OriginalExists(originalPath);
		}

		/// <summary>
		/// Classic graphics (the default): the original game's pictures are shown when its files are there. If false, the
		/// game looks as without them (the preference "Classic Graphics").
		/// </summary>
		public static bool ClassicGraphics { get; set; } = true;

		/// <summary>
		/// True if the player can choose: the original game's pictures of the map and units are there, and artwork for them too
		/// </summary>
		public static bool CanChooseGraphics => _enabled && !_replaceOriginals && new[] { "TER257.PIC", "SP257.PIC" }.All(
			name => File.Exists(OriginalFiles.PathOf(name)) && FindReplacement(name) != null);

		/// <summary>
		/// True if the original game's pictures are not there, and the player could add them
		/// </summary>
		public static bool CanAddOriginals => _enabled && !_replaceOriginals && !File.Exists(OriginalFiles.PathOf("TER257.PIC"));

		/// <summary>
		/// True if the original game's file is there and wanted. Without classic graphics the pictures that have a replacement
		/// count as missing, and so do their palettes. The Earth map (MAP.PIC) is no picture: it stays the original's.
		/// </summary>
		public static bool OriginalExists(string path)
		{
			if (!File.Exists(path))
				return false;

			if (ClassicGraphics || !_enabled)
				return true;

			string extension = Path.GetExtension(path).ToUpperInvariant();

			if ((extension != ".PIC" && extension != ".PAL") || Path.GetFileName(path).Equals("MAP.PIC", StringComparison.OrdinalIgnoreCase))
				return true;

			return FindReplacement(path) == null && !(extension == ".PAL" && OpenCiv1Game.IsBuiltInPalette(path));
		}

		private static bool _hiResEnabled = Environment.GetEnvironmentVariable("OPENCIV1_NO_HIRES") == null;

		/// <summary>
		/// If true, custom images also keep their full resolution (GBitmap.HiResScale times the original size) for display.
		/// </summary>
		public static bool HiResEnabled
		{
			get => _hiResEnabled;
			set => _hiResEnabled = value;
		}

		/// <summary>
		/// True if the original picture is missing but custom artwork replaces it, so the picture is made from the artwork alone.
		/// </summary>
		public static bool IsStandalone(string picPath)
		{
			return !OriginalExists(picPath) && Path.GetExtension(picPath).Equals(".pic", StringComparison.OrdinalIgnoreCase) && HasReplacement(picPath);
		}

		/// <summary>
		/// Makes a picture from custom artwork alone, used when the original picture is missing.
		/// The artwork is GBitmap.HiResScale times the size of the picture, and uses the built-in game palette.
		/// </summary>
		public static GBitmap? LoadStandalone(string picPath)
		{
			string? replacementPath = _enabled ? FindReplacement(picPath) : null;

			if (replacementPath == null)
				return null;

			GBitmap? earlier = LoadFinished(replacementPath);

			if (earlier != null)
				return earlier;

			using SKCodec? codec = SKCodec.Create(replacementPath);

			if (codec == null)
				return null;

			int width = codec.Info.Width / GBitmap.HiResScale;
			int height = codec.Info.Height / GBitmap.HiResScale;

			if (width < 1 || height < 1)
				return null;

			GBitmap? bitmap = Apply(picPath, new GBitmap(width, height), true);

			if (bitmap != null)
				KeepFinished(replacementPath, bitmap);

			return bitmap;
		}

		private const int MaximumFinishedBytes = 40_000_000;

		private sealed record FinishedPicture(string Path, bool HiRes, int Width, int Height, byte[] Pixels, uint[]? HiPixels, bool[]? HiValid)
		{
			public int Bytes => this.Pixels.Length + ((this.HiPixels?.Length ?? 0) * 4) + (this.HiValid?.Length ?? 0);
		}

		// the pictures made last from artwork alone, the latest at the end: making one takes seconds in the browser,
		// and some screens (the palace, a city) need the same ones each time they open
		private static readonly List<FinishedPicture> finished = new();

		private static void KeepFinished(string path, GBitmap bitmap)
		{
			FinishedPicture picture = new(path, _hiResEnabled, bitmap.Width, bitmap.Height, (byte[])bitmap.Pixels.Clone(),
				(uint[]?)bitmap.HiPixels?.Clone(), (bool[]?)bitmap.HiValid?.Clone());

			lock (finished)
			{
				finished.RemoveAll(p => p.Path == path);
				finished.Add(picture);

				while (finished.Count > 0 && finished.Sum(p => p.Bytes) > MaximumFinishedBytes)
				{
					finished.RemoveAt(0);
				}
			}
		}

		/// <summary>A copy of a picture made before (its user may draw on it), or null</summary>
		private static GBitmap? LoadFinished(string path)
		{
			FinishedPicture? picture;

			lock (finished)
			{
				picture = finished.Find(p => p.Path == path && p.HiRes == _hiResEnabled);

				if (picture == null)
					return null;

				finished.Remove(picture);
				finished.Add(picture);
			}

			GBitmap bitmap = new GBitmap(picture.Width, picture.Height);
			picture.Pixels.CopyTo(bitmap.Pixels, 0);

			if (picture.HiPixels != null && picture.HiValid != null)
			{
				bitmap.SetHiResPixels((uint[])picture.HiPixels.Clone());
				picture.HiValid.CopyTo(bitmap.HiValid!, 0);
			}

			return bitmap;
		}

		/// <summary>
		/// The built-in game palette as a palette structure ("M0" block, colors 0 - 255, 18 bit color values),
		/// used in place of the palette of a missing picture or palette file.
		/// </summary>
		public static byte[] DefaultPaletteStruct()
		{
			byte[] palette = new byte[6 + (256 * 3)];

			palette[0] = 0x4d;
			palette[1] = 0x30;
			palette[2] = (byte)((palette.Length - 4) & 0xff);
			palette[3] = (byte)((palette.Length - 4) >> 8);
			palette[4] = 0;
			palette[5] = 255;

			for (int i = 0; i < 256; i++)
			{
				Color color = GBitmap.ColorToColor18(GBitmapPalette.DefaultPalette[i]);

				palette[6 + (i * 3)] = color.R;
				palette[6 + (i * 3) + 1] = color.G;
				palette[6 + (i * 3) + 2] = color.B;
			}

			return palette;
		}

		/// <summary>The original picture, or custom artwork drawn over it when ReplaceOriginals is set.</summary>
		public static GBitmap? Apply(string picPath, GBitmap? original)
		{
			return _replaceOriginals ? Apply(picPath, original, false) : original;
		}

		private static GBitmap? Apply(string picPath, GBitmap? original, bool standalone)
		{
			if (!_enabled || original == null)
				return original;

			string? replacementPath = FindReplacement(picPath);

			if (replacementPath == null)
				return original;

			// Decoded without premultiplied alpha, so semi-transparent pixels keep their exact colour
			// (the game recolours some colours, for example the unit box, by exact match)
#if BROWSER
			System.Diagnostics.Stopwatch timing = System.Diagnostics.Stopwatch.StartNew();
#endif
			prefetched.TryGetValue(replacementPath, out SKBitmap? decodedEarlier);
			using SKBitmap? decodedNow = (decodedEarlier == null) ? DecodeUnpremultiplied(replacementPath) : null;
			SKBitmap? decoded = decodedEarlier ?? decodedNow;
#if BROWSER
			long decodeTime = timing.ElapsedMilliseconds;
#endif

			if (decoded == null)
				return original;

			using SKBitmap source = decoded.Copy(SKColorType.Rgba8888) ?? decoded;
			using SKBitmap scaled = Resize(source, original.Width, original.Height);

#if BROWSER
			long resizeTime = timing.ElapsedMilliseconds;
#endif
			bool hasTransparency = HasTransparency(scaled);
			// a picture made from artwork alone may use every color of the built-in palette
			byte[] allowedIndexes = standalone ? AllIndexes(hasTransparency) : GetUsedIndexes(original, hasTransparency);

			if (allowedIndexes.Length < 2)
				return original;

			Color[] palette = new Color[allowedIndexes.Length];

			for (int i = 0; i < allowedIndexes.Length; i++)
			{
				palette[i] = original.Palette[allowedIndexes[i]];
			}

			if (hasTransparency)
			{
				// sprite sheet: index 0 is transparent, no dithering so flat colors (like unit backgrounds) stay exact
				MapToPalette(scaled, original, allowedIndexes, palette);
			}
			else
			{
				DitherToPalette(scaled, original, allowedIndexes, palette);
			}

#if BROWSER
			long paletteTime = timing.ElapsedMilliseconds;
#endif
			if (_hiResEnabled)
			{
				using SKBitmap hi = Resize(source, original.HiWidth, original.HiHeight);
				uint[] hiPixels = new uint[original.HiWidth * original.HiHeight];
				byte[] hiBytes = PixelBytes(hi);

				for (int i = 0, j = 0; i < hiPixels.Length; i++, j += 4)
				{
					hiPixels[i] = ((uint)hiBytes[j + 3] << 24) | ((uint)hiBytes[j] << 16) | ((uint)hiBytes[j + 1] << 8) | hiBytes[j + 2];
				}

				original.SetHiResPixels(hiPixels);
				// (people are painted too, although they have no background: a plain grey suit is no flat colour of the game)
				bool painted = Path.GetFileName(picPath).StartsWith("PEOPLE", StringComparison.OrdinalIgnoreCase) ||
					Path.GetFileName(picPath).StartsWith("KING", StringComparison.OrdinalIgnoreCase);

				InvalidateFlatBlocks(original, !hasTransparency || painted);
			}
#if BROWSER
			Console.WriteLine($"OpenCiv1 picture {Path.GetFileName(replacementPath)}: decode {decodeTime} ms, resize {resizeTime - decodeTime} ms, palette {paletteTime - resizeTime} ms, hi-res {timing.ElapsedMilliseconds - paletteTime} ms");
#endif

			return original;
		}

		/// <summary>
		/// True if two opaque colours differ by at most a few steps in each channel (artwork painted in a palette
		/// colour may be a step off it, as the palette is stored with 6 bits a channel)
		/// </summary>
		private static bool NearlyEqual(uint a, uint b)
		{
			if ((a >> 24) != 0xff)
				return false;

			for (int shift = 0; shift <= 16; shift += 8)
			{
				if (Math.Abs((int)((a >> shift) & 0xff) - (int)((b >> shift) & 0xff)) > 5)
					return false;
			}

			return true;
		}

		/// <summary>
		/// High resolution blocks that are one flat color equal to their low resolution pixel color add nothing,
		/// and are drawn from the screen palette instead (keeps palette effects and player colors working there).
		/// In a painted picture (evenOnly) a block must be all one colour for that: a smooth sky comes near a palette colour here
		/// and there by chance, and would show specks once the palette changes.
		/// </summary>
		private static void InvalidateFlatBlocks(GBitmap bitmap, bool evenOnly)
		{
			uint[] hi = bitmap.HiPixels!;
			bool[] valid = bitmap.HiValid!;
			int scale = GBitmap.HiResScale;

			for (int y = 0; y < bitmap.Height; y++)
			{
				for (int x = 0; x < bitmap.Width; x++)
				{
					Color color = bitmap.Palette[bitmap.Pixels[(y * bitmap.Width) + x]];
					uint expected = 0xff000000 | ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
					bool transparent = bitmap.Pixels[(y * bitmap.Width) + x] == 0;
					uint first = hi[(y * scale * bitmap.HiWidth) + (x * scale)];
					bool flat = true;

					for (int i = 0; i < scale && flat; i++)
					{
						for (int j = 0; j < scale; j++)
						{
							uint pixel = hi[(((y * scale) + i) * bitmap.HiWidth) + (x * scale) + j];

							if (transparent ? (pixel >> 24) != 0 : (!NearlyEqual(pixel, expected) || (evenOnly && pixel != first)))
							{
								flat = false;
								break;
							}
						}
					}

					if (flat)
					{
						valid[(y * bitmap.Width) + x] = false;
					}
				}
			}
		}

		private static SKBitmap Resize(SKBitmap source, int width, int height)
		{
			SKImageInfo info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);

			if (source.Width == width && source.Height == height)
				return source.Copy(SKColorType.Rgba8888);

			// downscaling a lot looks better with mipmaps, upscaling with a cubic filter
			SKSamplingOptions sampling = (source.Width >= width * 2) ?
				new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear) :
				new SKSamplingOptions(SKCubicResampler.Mitchell);

			return source.Resize(info, sampling) ?? source.Copy(SKColorType.Rgba8888);
		}

		private static bool HasTransparency(SKBitmap bitmap)
		{
			byte[] bytes = PixelBytes(bitmap);

			for (int i = 3; i < bytes.Length; i += 4)
			{
				if (bytes[i] < 255)
					return true;
			}

			return false;
		}

		/// <summary>
		/// The pixels of an Rgba8888 bitmap as bytes (red, green, blue, alpha): reading them all at once is much quicker
		/// than GetPixel for each pixel, above all in the browser.
		/// </summary>
		private static byte[] PixelBytes(SKBitmap bitmap)
		{
			byte[] bytes = new byte[bitmap.Width * bitmap.Height * 4];

			System.Runtime.InteropServices.Marshal.Copy(bitmap.GetPixels(), bytes, 0, bytes.Length);

			return bytes;
		}

		private static void MapToPalette(SKBitmap source, GBitmap target, byte[] indexes, Color[] palette)
		{
			byte[] bytes = PixelBytes(source);
			// sprite sheets have few colors: each one is matched once (exactly, so flat colors stay exact)
			Dictionary<int, byte> nearest = new Dictionary<int, byte>();

			for (int y = 0; y < target.Height; y++)
			{
				for (int x = 0; x < target.Width; x++)
				{
					int index = (y * target.Width) + x;
					SKColor pixel = new SKColor(bytes[index * 4], bytes[(index * 4) + 1], bytes[(index * 4) + 2], bytes[(index * 4) + 3]);
					byte originalIndex = target.Pixels[index];
					Color originalColor = target.Palette[originalIndex];

					if (pixel.Alpha < 128)
					{
						target.Pixels[index] = 0;
					}
					else if (originalIndex != 0 && originalColor.R == pixel.Red && originalColor.G == pixel.Green && originalColor.B == pixel.Blue)
					{
						// unchanged pixel, keep its index (several indexes can share a color, and the game replaces some of them)
					}
					else
					{
						int color = (pixel.Red << 16) | (pixel.Green << 8) | pixel.Blue;

						if (!nearest.TryGetValue(color, out byte nearestIndex))
						{
							nearestIndex = indexes[FindNearest(palette, pixel.Red, pixel.Green, pixel.Blue)];
							nearest[color] = nearestIndex;
						}

						target.Pixels[index] = nearestIndex;
					}
				}
			}
		}

		private static byte[] AllIndexes(bool excludeTransparent)
		{
			List<byte> result = new List<byte>();

			for (int i = excludeTransparent ? 1 : 0; i < 256; i++)
			{
				result.Add((byte)i);
			}

			return result.ToArray();
		}

		private static byte[] GetUsedIndexes(GBitmap bitmap, bool excludeTransparent)
		{
			bool[] used = new bool[256];

			for (int i = 0; i < bitmap.Pixels.Length; i++)
			{
				used[bitmap.Pixels[i]] = true;
			}

			List<byte> result = new List<byte>();

			for (int i = 0; i < 256; i++)
			{
				if (used[i] && !(excludeTransparent && i == 0))
					result.Add((byte)i);
			}

			return result.ToArray();
		}

		/// <summary>
		/// Floyd-Steinberg dithering of the source image into the target bitmap pixels.
		/// </summary>
		private static void DitherToPalette(SKBitmap source, GBitmap target, byte[] indexes, Color[] palette)
		{
			int width = target.Width;
			int height = target.Height;
			float[] errorR = new float[(width + 2) * 2];
			float[] errorG = new float[(width + 2) * 2];
			float[] errorB = new float[(width + 2) * 2];
			byte[] bytes = PixelBytes(source);
			// the nearest palette color for each cell of a 64 x 64 x 64 color cube, found when first needed
			// (a cell is 4 levels of each channel wide, much less than the dithering's own error)
			short[] nearestInCube = new short[64 * 64 * 64];
			Array.Fill(nearestInCube, (short)-1);

			for (int y = 0; y < height; y++)
			{
				int currentRow = (y & 1) * (width + 2);
				int nextRow = ((y + 1) & 1) * (width + 2);

				Array.Clear(errorR, nextRow, width + 2);
				Array.Clear(errorG, nextRow, width + 2);
				Array.Clear(errorB, nextRow, width + 2);

				for (int x = 0; x < width; x++)
				{
					int p = ((y * width) + x) * 4;
					float r = Math.Clamp(bytes[p] + errorR[currentRow + x + 1], 0f, 255f);
					float g = Math.Clamp(bytes[p + 1] + errorG[currentRow + x + 1], 0f, 255f);
					float b = Math.Clamp(bytes[p + 2] + errorB[currentRow + x + 1], 0f, 255f);

					int cell = (((int)r >> 2) << 12) | (((int)g >> 2) << 6) | ((int)b >> 2);
					int best = nearestInCube[cell];

					if (best < 0)
					{
						// matched for the middle of the cell, so the result does not depend on which pixel came first
						best = FindNearest(palette, (((int)r >> 2) << 2) + 1.5f, (((int)g >> 2) << 2) + 1.5f, (((int)b >> 2) << 2) + 1.5f);
						nearestInCube[cell] = (short)best;
					}
					Color chosen = palette[best];

					target.Pixels[(y * width) + x] = indexes[best];

					float er = r - chosen.R;
					float eg = g - chosen.G;
					float eb = b - chosen.B;

					Spread(errorR, errorG, errorB, currentRow + x + 2, er, eg, eb, 7f / 16f);
					Spread(errorR, errorG, errorB, nextRow + x, er, eg, eb, 3f / 16f);
					Spread(errorR, errorG, errorB, nextRow + x + 1, er, eg, eb, 5f / 16f);
					Spread(errorR, errorG, errorB, nextRow + x + 2, er, eg, eb, 1f / 16f);
				}
			}
		}

		private static void Spread(float[] errorR, float[] errorG, float[] errorB, int index, float er, float eg, float eb, float weight)
		{
			errorR[index] += er * weight;
			errorG[index] += eg * weight;
			errorB[index] += eb * weight;
		}

		private static int FindNearest(Color[] palette, float r, float g, float b)
		{
			int best = 0;
			float bestDistance = float.MaxValue;

			for (int i = 0; i < palette.Length; i++)
			{
				// weighted RGB distance, approximates perceived difference
				float dr = r - palette[i].R;
				float dg = g - palette[i].G;
				float db = b - palette[i].B;
				float distance = (2f * dr * dr) + (4f * dg * dg) + (3f * db * db);

				if (distance < bestDistance)
				{
					bestDistance = distance;
					best = i;
				}
			}

			return best;
		}
	}
}
