using System;
using System.Collections.Generic;

namespace OpenCiv1.Graphics
{
	/// <summary>
	/// Turns one picture of a part of the map into another little by little (the land a unit discovers, while it walks there)
	/// </summary>
	public class HiResFade
	{
		private const int Block = GBitmap.HiResScale * GBitmap.HiResScale;

		// the blocks that change: their places on the screen, and both pictures of each, one after the other
		private readonly List<GPoint> places = new();
		private readonly List<uint> from = new();
		private readonly List<uint> to = new();

		/// <summary>
		/// Adds what changes in a part of the screen (in low resolution pixels, inside the screens) from one picture to the other
		/// </summary>
		public void Add(GBitmap before, GBitmap after, GRectangle part)
		{
			uint[] old = before.ReadHiResBlocks(part);
			uint[] next = after.ReadHiResBlocks(part);

			for (int i = 0; i < part.Width * part.Height; i++)
			{
				Span<uint> oldBlock = old.AsSpan(i * Block, Block), nextBlock = next.AsSpan(i * Block, Block);

				if (!oldBlock.SequenceEqual(nextBlock))
				{
					this.places.Add(new GPoint(part.X + (i % part.Width), part.Y + (i / part.Width)));
					this.from.AddRange(oldBlock);
					this.to.AddRange(nextBlock);
				}
			}
		}

		/// <summary>Whether anything changes at all (a step through known land uncovers nothing)</summary>
		public bool ChangesAnything => this.places.Count > 0;

		/// <summary>
		/// Draws what changes as it is after a part (0 to 1) of the fade
		/// </summary>
		public void Draw(GBitmap screen, float part)
		{
			uint share = (uint)(Math.Clamp(part, 0, 1) * 256);
			uint[] mixed = new uint[Block];

			for (int block = 0; block < this.places.Count; block++)
			{
				for (int i = 0; i < Block; i++)
				{
					mixed[i] = Mix(this.from[(block * Block) + i], this.to[(block * Block) + i], share);
				}

				screen.WriteHiResBlock(this.places[block].X, this.places[block].Y, mixed);
			}
		}

		// each of the four bytes is mixed: the colour, and how much the pixel is water
		private static uint Mix(uint from, uint to, uint share)
		{
			uint odd = ((((from >> 8) & 0xff00ff) * (256 - share)) + (((to >> 8) & 0xff00ff) * share)) & 0xff00ff00;
			uint even = ((((from & 0xff00ff) * (256 - share)) + ((to & 0xff00ff) * share)) >> 8) & 0xff00ff;

			return odd | even;
		}
	}
}
