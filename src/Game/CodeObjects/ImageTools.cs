using OpenCiv1.Graphics;
using System;

namespace OpenCiv1
{
	/// <summary>
	/// Image loading functions - RLE and LZW compression was used
	/// </summary>
	public class ImageTools
	{
		private OpenCiv1Game parent;

		public ImageTools(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		#region New Image loading functions
		/// <summary>
		/// Loads and .pic or .map Image from given filename
		/// </summary>
		/// <param name="screenID"></param>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <param name="filenamePtr"></param>
		/// <exception cref="Exception"></exception>
		public void F0_2fa1_01a2_LoadBitmapOrPalette(int screenID, int x, int y, string filename, bool applyPalette)
		{
			byte[] palette;

			F0_2fa1_01a2_LoadBitmapOrPalette(screenID, x, y, filename, out palette);

			if (applyPalette)
			{
				this.parent.Graphics.SetColorsFromColorStruct(palette);
			}
		}

		/// <summary>
		/// Loads and .pic or .map Image from given filename with optional palette data
		/// </summary>
		/// <param name="screenID"></param>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <param name="filename"></param>
		/// <param name="palette"></param>
		/// <exception cref="Exception"></exception>
		public void F0_2fa1_01a2_LoadBitmapOrPalette(int screenID, int x, int y, string filename, out byte[] palette)
		{
			string filename1 = OpenCiv1Game.ResourcePath + OpenCiv1Game.GetDOSFileName(filename);

			TestProbe.PictureShown(Path.GetFileName(OpenCiv1Game.GetDOSFileName(filename)));

			//this.CPU.Log.EnterBlock($"F0_2fa1_01a2_LoadBitmapOrPalette(0x{screenID:x4}, 0x{xPos:x4}, 0x{yPos:x4}, '{filename1}')");

			if (!CustomAssets.OriginalExists(filename1) && !OpenCiv1Game.ResourceExists(filename))
			{
				// Optional picture is missing (only the files checked at start are required):
				// show a blank picture and keep the current colors, so the screen still works without it
				TestProbe.MissingPicture(filename);

				if (screenID < 0)
				{
					TestProbe.StandInColours = true;
				}

				if (screenID >= 0 && this.parent.Graphics.Screens.ContainsKey(screenID))
				{
					GBitmap screen = this.parent.Graphics.Screens.GetValueByKey(screenID);

					screen.FillRectangle(new GRectangle(x, y, screen.Width - x, screen.Height - y), 0, PixelWriteModeEnum.Normal);
				}

				// (the map's palettes, BACK...: its replacement pictures use the built-in one, and the current colours may be black, in
				// the middle of a fade. Other screens set colours of their own before they ask for a palette: these stay)
				bool replaced = Path.GetExtension(filename1).Equals(".PAL", StringComparison.OrdinalIgnoreCase) &&
					Path.GetFileName(filename1).StartsWith("BACK", StringComparison.OrdinalIgnoreCase) &&
					CustomAssets.HasReplacement(Path.ChangeExtension(filename1, ".PIC"));

				palette = (replaced || OpenCiv1Game.IsBuiltInPalette(filename)) ? CustomAssets.DefaultPaletteStruct() : CurrentPaletteStruct();
				PlayerPalette.Apply(palette);

				return;
			}

			if (screenID < 0)
			{
				TestProbe.StandInColours = false;
			}

			if (screenID >= 0 && (Path.GetExtension(filename1).Equals(".pic", StringComparison.InvariantCultureIgnoreCase) ||
				Path.GetExtension(filename1).Equals(".map", StringComparison.InvariantCultureIgnoreCase)))
			{
				if (this.parent.Graphics.Screens.ContainsKey(screenID))
				{
					GBitmap screen = this.parent.Graphics.Screens.GetValueByKey(screenID);
					screen.LoadPIC(filename1, x, y, out palette);

					// a picture over the whole screen: it no longer shows the map
					if (x == 0 && y == 0)
						screen.ShowsMap = false;
				}
				else
				{
					throw new Exception($"The page {screenID} is not allocated");
				}
			}
			else
			{
				GBitmap.ReadPaletteFromPICFile(filename1, out palette);
			}

			PlayerPalette.Apply(palette);
		}

		/// <summary>
		/// The colors of screen 0 as a full 256 color palette structure, used in place of the palette of a missing picture
		/// </summary>
		private byte[] CurrentPaletteStruct()
		{
			GBitmapPalette colors = this.parent.Graphics.Screens.GetValueByKey(0).Palette;
			byte[] palette = new byte[6 + (256 * 3)];

			// "M0" palette block, colors 0 - 255, 18 bit color values
			palette[0] = 0x4d;
			palette[1] = 0x30;
			palette[2] = (byte)((palette.Length - 4) & 0xff);
			palette[3] = (byte)((palette.Length - 4) >> 8);
			palette[4] = 0;
			palette[5] = 255;

			for (int i = 0; i < 256; i++)
			{
				Avalonia.Media.Color color = GBitmap.ColorToColor18(colors[(byte)i]);

				palette[6 + (i * 3)] = color.R;
				palette[6 + (i * 3) + 1] = color.G;
				palette[6 + (i * 3) + 2] = color.B;
			}

			return palette;
		}

		/// <summary>
		/// Loads an Bitmap (Icon) from given image filename
		/// </summary>
		/// <param name="filenamePtr"></param>
		public int F0_2fa1_044c_LoadIcon(string filename)
		{
			return this.parent.Graphics.LoadIcon(filename);
		}
		#endregion
	}
}
