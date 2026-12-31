using OpenCiv1.Graphics;

namespace OpenCiv1
{
	/// <summary>
	/// The round badges that say on the painted map what a unit is doing, over its lower left corner, in place of the
	/// original's letters; and the smooth shapes they are made of
	/// </summary>
	public static class UnitBadge
	{
		public const uint Cream = 0xfffff6d8;
		public const uint Dark = 0xff2a2013;

		private const uint OnTheWay = 0xff2c5a78;
		private const uint AtWork = 0xff6b4a22;
		private const uint Fortifying = 0xff7a2e2a;
		private const uint OnSentry = 0xff50555e;

		private const int Size = 26;
		private const double Middle = Size / 2.0;

		/// <summary>
		/// A unit on its way (x, y: its square on the screen): an arrow the way it goes
		/// </summary>
		public static void DrawArrow(OpenCiv1Game game, int x, int y, GPoint way)
		{
			uint[] pixels = new uint[Size * Size];
			double length = Math.Max(1.0, Math.Sqrt((way.X * way.X) + (way.Y * way.Y)));
			double dx = way.X / length;
			double dy = way.Y / length;
			double tipX = Middle + (dx * 7.0);
			double tipY = Middle + (dy * 7.0);

			Dot(pixels, Size, Middle, Middle, 10.5, OnTheWay, Cream);
			Line(pixels, Size, Middle - (dx * 6.0), Middle - (dy * 6.0), tipX, tipY, 1.6, Cream, false);
			Line(pixels, Size, tipX, tipY, tipX - (dx * 5.0) - (dy * 5.0), tipY - (dy * 5.0) + (dx * 5.0), 1.6, Cream, false);
			Line(pixels, Size, tipX, tipY, tipX - (dx * 5.0) + (dy * 5.0), tipY - (dy * 5.0) - (dx * 5.0), 1.6, Cream, false);

			DrawOver(game, new GPoint(x, y), pixels, Size, 1, (16 * GBitmap.HiResScale) - Size - 1);
		}

		/// <summary>
		/// A fortified unit: a shield, on the colour of one that is still fortifying itself
		/// </summary>
		public static void DrawShield(OpenCiv1Game game, int x, int y)
		{
			uint[] pixels = new uint[Size * Size];

			Dot(pixels, Size, Middle, Middle, 10.5, Fortifying, Cream);
			Shape(pixels, Size, (px, py) =>
			{
				// straight sides that round to a point below
				double down = Math.Clamp((py - 11.5) / 7.5, 0.0, 1.0);
				double half = 5.5 * Math.Sqrt(1.0 - (down * down));

				return Math.Max(Math.Abs(px - Middle) - half, Math.Max(7.5 - py, py - 19.0));
			}, Cream, null);
			Line(pixels, Size, Middle, 9, Middle, 16.5, 0.6, Fortifying, false);
			Line(pixels, Size, 9.5, 12, 16.5, 12, 0.6, Fortifying, false);

			DrawOver(game, new GPoint(x, y), pixels, Size, 1, (16 * GBitmap.HiResScale) - Size - 1);
		}

		/// <summary>
		/// A unit on sentry: an S
		/// </summary>
		public static void DrawSentry(OpenCiv1Game game, int x, int y) => DrawLetter(game, x, y, 'S', OnSentry);

		/// <summary>
		/// A unit that is fortifying itself (F), or at work (F too for a fortress, I, M, P for pollution, or R): the letter of it
		/// </summary>
		public static void DrawLetter(OpenCiv1Game game, int x, int y, char letter, bool work) =>
			DrawLetter(game, x, y, letter, work ? AtWork : Fortifying);

		private static void DrawLetter(OpenCiv1Game game, int x, int y, char letter, uint colour)
		{
			uint[] pixels = new uint[Size * Size];

			Dot(pixels, Size, Middle, Middle, 10.5, colour, Cream);

			foreach (double[] stroke in Strokes(letter))
			{
				// from point to point
				for (int i = 0; i + 3 < stroke.Length; i += 2)
				{
					Line(pixels, Size, stroke[i], stroke[i + 1], stroke[i + 2], stroke[i + 3], 1.35, Cream, false);
				}
			}

			DrawOver(game, new GPoint(x, y), pixels, Size, 1, (16 * GBitmap.HiResScale) - Size - 1);
		}

		/// <summary>
		/// The strokes of a letter, each the points (x, y, x, y...) it goes through
		/// </summary>
		private static double[][] Strokes(char letter)
		{
			return letter switch
			{
				'F' => [[10.5, 18.5, 10.5, 8, 16.5, 8], [10.5, 13, 15.5, 13]],
				'I' => [[13, 8, 13, 18.5], [10.5, 8, 15.5, 8], [10.5, 18.5, 15.5, 18.5]],
				'M' => [[8.5, 18.5, 8.5, 8, 13, 14, 17.5, 8, 17.5, 18.5]],
				'P' => [[10.5, 18.5, 10.5, 8, 14.5, 8, 16.5, 9.5, 16.5, 12, 14.5, 13.5, 10.5, 13.5]],
				'R' => [[10, 18.5, 10, 8, 14.5, 8, 16.5, 9.5, 16.5, 11.5, 14.5, 13, 10, 13], [13.5, 13, 16.8, 18.5]],
				'S' => [[16.2, 9.5, 14.8, 8, 11.5, 8, 9.9, 9.6, 9.9, 11.3, 11.3, 12.8, 14.8, 13.7, 16.2, 15.2, 16.2, 17, 14.8, 18.5, 11.3, 18.5, 9.8, 17]],
				_ => [[10, 10, 11.5, 8, 14.5, 8, 16, 10, 15.5, 12, 13, 13.5, 13, 15], [13, 18.5, 13, 18.6]]
			};
		}

		/// <summary>
		/// Draws size x size pixels on the painted map, right and down (in its fine pixels) from a point of the screen
		/// </summary>
		public static void DrawOver(OpenCiv1Game game, GPoint at, uint[] pixels, int size, int right, int down)
		{
			GBitmap screen = game.Graphics.Screens.GetValueByKey(game.Var_aa_Screen0_Rectangle.ScreenID);

			screen.DrawHiResOver((at.X * GBitmap.HiResScale) + right, (at.Y * GBitmap.HiResScale) + down, size, size, pixels);
		}

		/// <summary>
		/// A round dot with a thin rim, its edges smooth
		/// </summary>
		public static void Dot(uint[] pixels, int size, double cx, double cy, double radius, uint colour, uint rim = Dark)
		{
			Shape(pixels, size, (x, y) => Math.Sqrt(((x - cx) * (x - cx)) + ((y - cy) * (y - cy))) - radius, colour, rim);
		}

		public static void Line(uint[] pixels, int size, double ax, double ay, double bx, double by, double radius, uint colour, bool rim = true)
		{
			double dx = bx - ax;
			double dy = by - ay;
			double length = Math.Max(0.001, (dx * dx) + (dy * dy));

			Shape(pixels, size, (x, y) =>
			{
				double t = Math.Clamp((((x - ax) * dx) + ((y - ay) * dy)) / length, 0.0, 1.0);
				double ex = ax + (t * dx) - x;
				double ey = ay + (t * dy) - y;

				return Math.Sqrt((ex * ex) + (ey * ey)) - radius;
			}, colour, rim ? Dark : null);
		}

		/// <summary>
		/// Paints a shape given by how far a point is outside it (less than 0 inside), with a rim 1.5 pixels wide around it
		/// </summary>
		private static void Shape(uint[] pixels, int size, Func<double, double, double> outside, uint colour, uint? rim)
		{
			for (int j = 0; j < size; j++)
			{
				for (int i = 0; i < size; i++)
				{
					double distance = outside(i + 0.5, j + 0.5);
					int index = (j * size) + i;

					if (rim != null)
						pixels[index] = Over(rim.Value, 2.0 - distance, pixels[index]);

					pixels[index] = Over(colour, 0.5 - distance, pixels[index]);
				}
			}
		}

		/// <summary>
		/// A colour laid over a pixel, covering it as much as given (0 - 1)
		/// </summary>
		private static uint Over(uint colour, double cover, uint under)
		{
			cover = Math.Clamp(cover, 0.0, 1.0);

			if (cover <= 0.0)
				return under;

			double below = (under >> 24) / 255.0 * (1.0 - cover);
			double alpha = cover + below;
			uint result = (uint)Math.Round(alpha * 255.0) << 24;

			for (int shift = 0; shift <= 16; shift += 8)
			{
				double part = ((((colour >> shift) & 0xff) * cover) + (((under >> shift) & 0xff) * below)) / alpha;
				result |= (uint)Math.Round(part) << shift;
			}

			return result;
		}
	}
}
