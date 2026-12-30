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

		private readonly GRectangle region;
		private readonly uint[] from;
		private uint[] to = Array.Empty<uint>();
		// the blocks that change: their places in the region, row by row
		private readonly List<int> changing = new();

		/// <summary>
		/// Keeps what the screen shows now in the region (in low resolution pixels, inside the screen)
		/// </summary>
		public HiResFade(GBitmap screen, GRectangle region)
		{
			this.region = region;
			this.from = screen.ReadHiResBlocks(region);
		}

		/// <summary>
		/// The screen shows now what the fade ends with. The unchanged square (where the unit sets off) is not faded.
		/// </summary>
		public void EndsWith(GBitmap screen, GRectangle unchanged)
		{
			this.to = screen.ReadHiResBlocks(this.region);

			for (int i = 0; i < this.region.Width * this.region.Height; i++)
			{
				int x = this.region.X + (i % this.region.Width);
				int y = this.region.Y + (i / this.region.Width);

				if (x >= unchanged.X && x < unchanged.X + unchanged.Width && y >= unchanged.Y && y < unchanged.Y + unchanged.Height)
					continue;

				if (!this.from.AsSpan(i * Block, Block).SequenceEqual(this.to.AsSpan(i * Block, Block)))
				{
					this.changing.Add(i);
				}
			}
		}

		/// <summary>Whether anything changes at all (a step through known land uncovers nothing)</summary>
		public bool ChangesAnything => this.changing.Count > 0;

		/// <summary>
		/// Draws the region as it is after a part (0 to 1) of the fade
		/// </summary>
		public void Draw(GBitmap screen, float part)
		{
			uint share = (uint)(Math.Clamp(part, 0, 1) * 256);
			uint[] mixed = new uint[Block];

			foreach (int block in this.changing)
			{
				for (int i = 0; i < Block; i++)
				{
					mixed[i] = Mix(this.from[(block * Block) + i], this.to[(block * Block) + i], share);
				}

				screen.WriteHiResBlock(this.region.X + (block % this.region.Width), this.region.Y + (block / this.region.Width), mixed);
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
