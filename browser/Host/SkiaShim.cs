using System.IO.Compression;
using System.Runtime.InteropServices;

// The few SkiaSharp types that Graphics/CustomAssets.cs uses, in managed code, for the browser build only.
// SkiaSharp's native library would need the WebAssembly runtime to be re-linked, which fails with threads
// on .NET 10.0.x, so PNG files are decoded here instead (8-bit, non-interlaced: grey, RGB, palette, RGBA).
namespace SkiaSharp
{
	public enum SKColorType
	{
		Rgba8888,
		Bgra8888
	}

	public enum SKAlphaType
	{
		Unpremul,
		Premul,
		Opaque
	}

	public enum SKCodecResult
	{
		Success,
		Error
	}

	public enum SKFilterMode
	{
		Nearest,
		Linear
	}

	public enum SKMipmapMode
	{
		None,
		Nearest,
		Linear
	}

	public enum SKEncodedImageFormat
	{
		Png
	}

	public readonly struct SKCubicResampler
	{
		public static SKCubicResampler Mitchell => default;
	}

	public readonly struct SKSamplingOptions
	{
		public SKSamplingOptions(SKFilterMode filter, SKMipmapMode mipmap)
		{
		}

		public SKSamplingOptions(SKCubicResampler resampler)
		{
		}
	}

	public readonly struct SKColor
	{
		public SKColor(byte red, byte green, byte blue) : this(red, green, blue, 255)
		{
		}

		public SKColor(byte red, byte green, byte blue, byte alpha)
		{
			this.Red = red;
			this.Green = green;
			this.Blue = blue;
			this.Alpha = alpha;
		}

		public byte Red { get; }

		public byte Green { get; }

		public byte Blue { get; }

		public byte Alpha { get; }
	}

	public readonly struct SKImageInfo
	{
		public SKImageInfo(int width, int height, SKColorType colorType = SKColorType.Rgba8888, SKAlphaType alphaType = SKAlphaType.Unpremul)
		{
			this.Width = width;
			this.Height = height;
		}

		public int Width { get; }

		public int Height { get; }
	}

	/// <summary>An RGBA image (not premultiplied) in unmanaged memory, as SKBitmap.GetPixels() hands out a pointer.</summary>
	public sealed class SKBitmap : IDisposable
	{
		private IntPtr pixels;

		public SKBitmap(SKImageInfo info)
		{
			this.Width = info.Width;
			this.Height = info.Height;
			this.pixels = Marshal.AllocHGlobal(Math.Max(1, this.Width * this.Height * 4));
		}

		public SKBitmap(int width, int height, SKColorType colorType, SKAlphaType alphaType) : this(new SKImageInfo(width, height))
		{
		}

		public int Width { get; }

		public int Height { get; }

		public IntPtr GetPixels() => this.pixels;

		public void SetPixel(int x, int y, SKColor color)
		{
			Span<byte> b = this.Bytes;
			int i = ((y * this.Width) + x) * 4;

			b[i] = color.Red;
			b[i + 1] = color.Green;
			b[i + 2] = color.Blue;
			b[i + 3] = color.Alpha;
		}

		/// <summary>Not available in the browser build (only a debugging helper of the game uses it).</summary>
		public bool Encode(Stream output, SKEncodedImageFormat format, int quality) => throw new NotSupportedException("PNG encoding is not available in the browser");

		public unsafe Span<byte> Bytes => new Span<byte>((void*)this.pixels, this.Width * this.Height * 4);

		public SKColor GetPixel(int x, int y)
		{
			Span<byte> b = this.Bytes;
			int i = ((y * this.Width) + x) * 4;

			return new SKColor(b[i], b[i + 1], b[i + 2], b[i + 3]);
		}

		public SKBitmap Copy(SKColorType colorType)
		{
			SKBitmap copy = new SKBitmap(new SKImageInfo(this.Width, this.Height));
			this.Bytes.CopyTo(copy.Bytes);

			return copy;
		}

		/// <summary>Scales by averaging the source pixels under each target pixel (box filter), weighted by alpha.</summary>
		public SKBitmap? Resize(SKImageInfo info, SKSamplingOptions sampling)
		{
			SKBitmap target = new SKBitmap(info);
			Span<byte> src = this.Bytes;
			Span<byte> dst = target.Bytes;

			for (int y = 0; y < info.Height; y++)
			{
				int y0 = y * this.Height / info.Height;
				int y1 = Math.Max(y0 + 1, (y + 1) * this.Height / info.Height);

				for (int x = 0; x < info.Width; x++)
				{
					int x0 = x * this.Width / info.Width;
					int x1 = Math.Max(x0 + 1, (x + 1) * this.Width / info.Width);
					long r = 0, g = 0, b = 0, a = 0;
					int count = 0;

					for (int sy = y0; sy < y1; sy++)
					{
						for (int sx = x0; sx < x1; sx++)
						{
							int i = ((sy * this.Width) + sx) * 4;
							int alpha = src[i + 3];

							r += src[i] * alpha;
							g += src[i + 1] * alpha;
							b += src[i + 2] * alpha;
							a += alpha;
							count++;
						}
					}

					int o = ((y * info.Width) + x) * 4;

					if (a > 0)
					{
						dst[o] = (byte)(r / a);
						dst[o + 1] = (byte)(g / a);
						dst[o + 2] = (byte)(b / a);
					}
					else
					{
						dst[o] = dst[o + 1] = dst[o + 2] = 0;
					}

					dst[o + 3] = (byte)(a / count);
				}
			}

			return target;
		}

		public void Dispose()
		{
			if (this.pixels != IntPtr.Zero)
			{
				Marshal.FreeHGlobal(this.pixels);
				this.pixels = IntPtr.Zero;
			}
		}
	}

	/// <summary>Reads a PNG file into RGBA.</summary>
	public sealed class SKCodec : IDisposable
	{
		private readonly byte[] rgba;

		private SKCodec(int width, int height, byte[] rgba)
		{
			this.Info = new SKImageInfo(width, height);
			this.rgba = rgba;
		}

		public SKImageInfo Info { get; }

		public static SKCodec? Create(string path)
		{
			try
			{
				return Decode(File.ReadAllBytes(path));
			}
			catch (Exception e) when (e is IOException or InvalidDataException or NotSupportedException or IndexOutOfRangeException)
			{
				Console.WriteLine($"Can not read '{path}': {e.Message}");
				return null;
			}
		}

		public SKCodecResult GetPixels(SKImageInfo info, IntPtr target)
		{
			if (info.Width != this.Info.Width || info.Height != this.Info.Height)
				return SKCodecResult.Error;

			Marshal.Copy(this.rgba, 0, target, this.rgba.Length);

			return SKCodecResult.Success;
		}

		public void Dispose()
		{
		}

		private static uint ReadUInt32(byte[] data, int offset) =>
			((uint)data[offset] << 24) | ((uint)data[offset + 1] << 16) | ((uint)data[offset + 2] << 8) | data[offset + 3];

		private static SKCodec? Decode(byte[] data)
		{
			if (data.Length < 8 || data[0] != 0x89 || data[1] != (byte)'P' || data[2] != (byte)'N' || data[3] != (byte)'G')
				throw new NotSupportedException("not a PNG file");

			int width = 0, height = 0, bitDepth = 0, colorType = 0, interlace = 0;
			byte[] palette = Array.Empty<byte>();
			byte[] paletteAlpha = Array.Empty<byte>();
			using MemoryStream compressed = new MemoryStream();
			int position = 8;

			while (position + 8 <= data.Length)
			{
				int length = (int)ReadUInt32(data, position);
				string type = System.Text.Encoding.ASCII.GetString(data, position + 4, 4);
				int start = position + 8;

				switch (type)
				{
					case "IHDR":
						width = (int)ReadUInt32(data, start);
						height = (int)ReadUInt32(data, start + 4);
						bitDepth = data[start + 8];
						colorType = data[start + 9];
						interlace = data[start + 12];
						break;

					case "PLTE":
						palette = data.AsSpan(start, length).ToArray();
						break;

					case "tRNS":
						paletteAlpha = data.AsSpan(start, length).ToArray();
						break;

					case "IDAT":
						compressed.Write(data, start, length);
						break;
				}

				if (type == "IEND")
					break;

				position = start + length + 4;
			}

			if (bitDepth != 8 || interlace != 0)
				throw new NotSupportedException($"PNG with bit depth {bitDepth} or interlacing is not supported");

			int channels = colorType switch { 0 => 1, 2 => 3, 3 => 1, 4 => 2, 6 => 4, _ => throw new NotSupportedException($"PNG color type {colorType}") };
			int stride = width * channels;
			byte[] raw = new byte[(stride + 1) * height];

			compressed.Position = 0;
			using (ZLibStream inflate = new ZLibStream(compressed, CompressionMode.Decompress))
			{
				int read = 0;

				while (read < raw.Length)
				{
					int n = inflate.Read(raw, read, raw.Length - read);

					if (n == 0)
						break;

					read += n;
				}
			}

			byte[] current = new byte[stride];
			byte[] previous = new byte[stride];
			byte[] rgba = new byte[width * height * 4];

			for (int y = 0; y < height; y++)
			{
				int filter = raw[y * (stride + 1)];
				Array.Copy(raw, (y * (stride + 1)) + 1, current, 0, stride);

				for (int i = 0; i < stride; i++)
				{
					int left = i >= channels ? current[i - channels] : 0;
					int up = previous[i];
					int upLeft = i >= channels ? previous[i - channels] : 0;

					current[i] = filter switch
					{
						1 => (byte)(current[i] + left),
						2 => (byte)(current[i] + up),
						3 => (byte)(current[i] + ((left + up) >> 1)),
						4 => (byte)(current[i] + Paeth(left, up, upLeft)),
						_ => current[i]
					};
				}

				for (int x = 0; x < width; x++)
				{
					int o = ((y * width) + x) * 4;
					int s = x * channels;

					switch (colorType)
					{
						case 0:
							rgba[o] = rgba[o + 1] = rgba[o + 2] = current[s];
							rgba[o + 3] = 255;
							break;

						case 2:
							rgba[o] = current[s];
							rgba[o + 1] = current[s + 1];
							rgba[o + 2] = current[s + 2];
							rgba[o + 3] = 255;
							break;

						case 3:
							int index = current[s];
							rgba[o] = palette[index * 3];
							rgba[o + 1] = palette[(index * 3) + 1];
							rgba[o + 2] = palette[(index * 3) + 2];
							rgba[o + 3] = index < paletteAlpha.Length ? paletteAlpha[index] : (byte)255;
							break;

						case 4:
							rgba[o] = rgba[o + 1] = rgba[o + 2] = current[s];
							rgba[o + 3] = current[s + 1];
							break;

						default:
							rgba[o] = current[s];
							rgba[o + 1] = current[s + 1];
							rgba[o + 2] = current[s + 2];
							rgba[o + 3] = current[s + 3];
							break;
					}
				}

				(previous, current) = (current, previous);
			}

			return new SKCodec(width, height, rgba);
		}

		private static int Paeth(int a, int b, int c)
		{
			int p = a + b - c;
			int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);

			return (pa <= pb && pa <= pc) ? a : (pb <= pc ? b : c);
		}
	}
}
