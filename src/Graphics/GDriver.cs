using Avalonia.Media;
using IRB.Collections.Generic;
using IRB.RNG;
using OpenCiv1.Resources;
using OpenCiv1.UI;
using System;
using System.IO.Compression;

namespace OpenCiv1.Graphics
{
	public class GDriver
	{
		private OpenCiv1Game parent;

		private BDictionary<int, GBitmap> screens = new BDictionary<int, GBitmap>();
		private int nextBitmapID = 0xb000;
		private BDictionary<int, GBitmap> bitmaps = new BDictionary<int, GBitmap>();
		private GFonts fonts;

		public GDriver(OpenCiv1Game parent)
		{
			this.parent = parent;

			this.screens.Add(0, new GBitmap()); // Main screen

			byte[] fonts = CommonResources.Fonts_xml;

			Stream fonts1 = new GZipStream(new MemoryStream(fonts), CompressionMode.Decompress);
			//Stream fonts1 = new MemoryStream(fonts);
			this.fonts = GFonts.Deserialize(fonts1);
			this.fonts.AddOverhangPixels();

			fonts1.Close();
			
			//Stream writer = new GZipStream(new FileStream("Fonts.xml.gz", FileMode.Create), CompressionMode.Compress);
			//writer.Write(fonts, 0, fonts.Length);
			//writer.Flush();
			//writer.Close();
		}

		#region Properties
		public BDictionary<int, GBitmap> Screens
		{
			get { return this.screens; }
		}

		public BDictionary<int, GBitmap> Bitmaps
		{
			get { return this.bitmaps; }
		}
		#endregion

		#region Memory and Initialization functions
		public void AllocateScreen(int screenID)
		{
			// function body
			if (!this.screens.ContainsKey(screenID))
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					GBitmap bitmap = new GBitmap();
					bitmap.Visible = false; // additional screens are not shown by default
					this.screens.Add(screenID, bitmap);
				}
			}
		}

		/// <summary>True when nobody sees the screen (a game between bots): lines and rectangles are not drawn then</summary>
		public bool NoScreen { get; set; } = false;

		/// <summary>
		/// Free resource, shows Memory error dialog if an error happens
		/// </summary>
		/// <param name="bitmapID"></param>
		/// <param name="stringPtr"></param>
		public void FreeResource(int bitmapID, string text)
		{
			//this.oCPU.Log.EnterBlock($"F0_2dc4_0523_FreeResource({bitmapID}, \"{text}\")");

			// function body
			// ignore unallocated bitmaps
			if (bitmapID != 0)
			{
				// Instruction address 0x2dc4:0x0529, size: 5
				if (this.parent.Graphics.Bitmaps.ContainsKey(bitmapID))
				{
					this.parent.Graphics.Bitmaps.RemoveByKey(bitmapID);
				}
				else
				{
					// Instruction address 0x2dc4:0x0570, size: 5
					if (string.IsNullOrEmpty(text))
					{
						MessageBox.Show("Unspecified memory error", "Memory error", MessageBoxIcon.Error, MessageBoxButtons.OK);
					}
					else
					{
						MessageBox.Show(text, "Memory error", MessageBoxIcon.Error, MessageBoxButtons.OK);
					}
				}
			}
		}
		#endregion

		#region Palette functions
		public void SetPaletteColor(byte index, Color color)
		{
			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				// set colors to all planes, as this is what original code does
				for (int i = 0; i < this.screens.Count; i++)
				{
					this.screens[i].Value.SetPaletteColor(index, color);
				}
			}
		}

		public void SetPaletteFromBitmap(GBitmap bitmap)
		{
			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				// set colors to all planes, as this is what original code does
				for (int i = 0; i < this.screens.Count; i++)
				{
					this.screens[i].Value.SetPaletteFromBitmap(bitmap);
					PlayerPalette.Apply(this.screens[i].Value.Palette);
				}
			}
		}

		/// <summary>
		/// Adds the players' colours of a game with more than 7 civilizations to the palette, or no longer keeps them there
		/// </summary>
		public void SetPlayerPalette(bool bigGame)
		{
			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				PlayerPalette.Active = bigGame;

				for (int i = 0; i < this.screens.Count; i++)
				{
					PlayerPalette.Apply(this.screens[i].Value.Palette);
				}
			}
		}

		public Color GetPaletteColor(byte index)
		{
			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				// set colors to all planes, as this is what original code does
				if (this.screens.Count > 0)
				{
					return this.screens[0].Value.GetPaletteColor(index);
				}
			}

			return Color.FromUInt32(0);
		}

		public void F0_VGA_0162_SetColorsFromColorStruct(byte[] colorStruct)
		{
			// function body
			int colorStructPtr = 0;

			if (colorStruct[0] == 0x4d && colorStruct[1] == 0x30)
			{
				int iFrom = colorStruct[4];
				int iTo = colorStruct[5];
				int iCount = (iTo - iFrom) + 1;

				colorStructPtr += 6;

				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					Color[] aColors = new Color[iCount];

					for (int i = 0; i < iCount; i++)
					{
						aColors[i] = GBitmap.Color18ToColor(colorStruct[colorStructPtr + (i * 3)],
							colorStruct[colorStructPtr + (i * 3) + 1], colorStruct[colorStructPtr + (i * 3) + 2]);

						//this.oCPU.Log.WriteLine($"Setting palette index {iFrom + i}, #{aColors[i].A:x2}{aColors[i].R:x2}{aColors[i].G:x2}{aColors[i].B:x2}");
					}

					// set colors to all planes, as this is what original code does
					for (int i = 0; i < this.screens.Count; i++)
					{
						this.screens[i].Value.SetPaletteFromColorArray(aColors, iFrom, iFrom, iCount);
						PlayerPalette.Apply(this.screens[i].Value.Palette);
					}
				}
			}
		}

		public void SetColorsFromColorStruct(byte[] colorStruct)
		{
			int iStructPos = 0;

			if (colorStruct[iStructPos] == 0x4d && colorStruct[iStructPos + 1] == 0x30)
			{
				int iFrom = colorStruct[iStructPos + 4];
				int iTo = colorStruct[iStructPos + 5];
				int iCount = (iTo - iFrom) + 1;
				iStructPos += 6;

				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					Color[] aColors = new Color[iCount];

					for (int i = 0; i < iCount; i++)
					{
						aColors[i] = GBitmap.Color18ToColor(colorStruct[iStructPos + (i * 3)],
							colorStruct[iStructPos + (i * 3) + 1],
							colorStruct[iStructPos + (i * 3) + 2]);
					}

					// set colors to all screens, as this is what original code does
					for (int i = 0; i < this.screens.Count; i++)
					{
						this.screens[i].Value.SetPaletteFromColorArray(aColors, iFrom, iFrom, iCount);
						PlayerPalette.Apply(this.screens[i].Value.Palette);
					}
				}
			}
		}
		#endregion

		#region Drawing functions
		public void F0_VGA_06b7_DrawScreenToScreen0WithEffect(int screenID)
		{
			if (this.parent.BotsOnly)
				return;

			// function body
			if (this.parent.GlobalPreferences.Debug.FastMode)
			{
				F0_VGA_06b7_DrawScreenToScreen0(screenID);
			}
			else
			{
				// this is either random fade in image, or a scrolling from right to left
				if (screenID != 0)
				{
					if (this.screens.ContainsKey(screenID))
					{
						MT19937 oRNG = new MT19937();
						GBitmap screen0 = this.screens.GetValueByKey(0);
						GBitmap newScreen = this.screens.GetValueByKey(screenID);
						bool[,] aPixels = new bool[newScreen.Width, newScreen.Height];

						for (int i = 0; i < newScreen.Width; i++)
						{
							for (int j = 0; j < newScreen.Height; j++)
							{
								aPixels[i, j] = false;
							}
						}

						int iCount = 0;
						int iPixelCount = newScreen.Width * newScreen.Height;

						while (iCount < iPixelCount)
						{
							// draw it in batches, because of the slow timer
							lock (OpenCiv1Game.KeyboardAndMouseLock)
							{
								for (int k = 0; k < 80 && iCount < iPixelCount; k++)
								{
									int xPos = oRNG.Next(newScreen.Width);
									int yPos = oRNG.Next(newScreen.Height);

									while (aPixels[xPos, yPos])
									{
										xPos = oRNG.Next(newScreen.Width);
										yPos = oRNG.Next(newScreen.Height);
									}

									aPixels[xPos, yPos] = true;
									iCount++;
									// (with its high resolution block, or a painting would be left as its 256 colour version)
									screen0.DrawBitmap(xPos, yPos, newScreen, new GRectangle(xPos, yPos, 1, 1), false);
								}
							}

							if (this.parent.kbhit() != 0 || this.parent.PeekMouseEvent().Buttons != MouseButtonsEnum.None)
							{
								screen0.DrawBitmap(newScreen);
								break;
							}

							Thread.Sleep(1);
						}
					}
					else
					{
						throw new Exception($"The screen {screenID} is not allocated");
					}
				}
			}
		}

		public void F0_VGA_06b7_DrawScreenToScreen0(int screenID)
		{
			// function body
			if (screenID != 0)
			{
				if (this.screens.ContainsKey(screenID))
				{
					GBitmap screen0 = this.screens.GetValueByKey(0);
					GBitmap newScreen = this.screens.GetValueByKey(screenID);

					lock (OpenCiv1Game.KeyboardAndMouseLock)
					{
						screen0.DrawBitmap(newScreen);
					}
				}
				else
				{
					throw new Exception($"The screen {screenID} is not allocated");
				}
			}
		}

		public void F0_VGA_07d8_DrawImage(CRectangle srcRect, int xFrom, int yFrom, int width, int height, CRectangle dstRect, int xTo, int yTo)
		{
			if (this.parent.BotsOnly)
				return;

			// a whole screen copied (to keep or put back what is on it): the whole width of a wide screen, with whether it shows the map
			bool wholeScreen = IsWholeScreen(srcRect, xFrom, yFrom, width, height) && IsWholeScreen(dstRect, xTo, yTo, width, height);

			if (wholeScreen)
			{
				width = OpenCiv1Game.ScreenWidth;
			}

			int iXOffsetFrom = srcRect.Left + xFrom;
			int iYOffsetFrom = srcRect.Top + yFrom;
			int iXOffsetTo = dstRect.Left + xTo;
			int iYOffsetTo = dstRect.Top + yTo;

			// function body
			if (this.screens.ContainsKey(srcRect.ScreenID))
			{
				GBitmap srcBitmap = this.screens.GetValueByKey(srcRect.ScreenID);

				if (this.screens.ContainsKey(dstRect.ScreenID))
				{
					lock (OpenCiv1Game.KeyboardAndMouseLock)
					{
						GBitmap destBitmap = this.screens.GetValueByKey(dstRect.ScreenID);

						destBitmap.DrawBitmap(iXOffsetTo, iYOffsetTo, srcBitmap, new GRectangle(iXOffsetFrom, iYOffsetFrom, width, height), false);

						if (wholeScreen)
							destBitmap.ShowsMap = srcBitmap.ShowsMap;
					}
				}
				else
				{
					throw new Exception($"The screen {dstRect.ScreenID} is not allocated");
				}
			}
			else
			{
				throw new Exception($"The screen {srcRect.ScreenID} is not allocated");
			}
		}

		public int BitmapToBitmap(GBitmap bitmap, int x, int y, int width, int height)
		{
			int newBitmapID = -1;

			// function body
			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				GBitmap newBitmap = new GBitmap(width, height);
				GRectangle rect = new GRectangle(x, y, width, height);
				newBitmapID = this.nextBitmapID;

				newBitmap.CopyPalette(bitmap);

				newBitmap.DrawBitmap(0, 0, bitmap, rect, false);

				this.bitmaps.Add(newBitmapID, newBitmap);

				this.nextBitmapID++;
			}

			return newBitmapID;
		}

		public int F0_VGA_0b85_ScreenToBitmap(int screenID, int x, int y, int width, int height)
		{
			int newBitmapID = -1;

			// function body
			if (this.screens.ContainsKey(screenID))
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					GBitmap screen = this.screens.GetValueByKey(screenID);
					GBitmap bitmap = new GBitmap(width, height);
					GRectangle rect = new GRectangle(x, y, width, height);
					newBitmapID = this.nextBitmapID;

					// the new bitmap gets the screen's colors (the other way round, the screen lost its own)
					bitmap.CopyPalette(screen);

					bitmap.DrawBitmap(0, 0, screen, rect, false);

					this.bitmaps.Add(newBitmapID, bitmap);

					//bitmap.Bitmap.SaveToPIC($"Bitmaps{Path.DirectorySeparatorChar}Image_{this.iNextBitmapID:x4}.png", ImageFormat.Png);

					this.nextBitmapID++;
				}
			}
			else
			{
				throw new Exception($"The screen {screenID} is not allocated");
			}

			return newBitmapID;
		}

		public void F0_VGA_0c3e_DrawBitmapToScreen(CRectangle rect, int x, int y, int bitmapID)
		{
			if (this.parent.BotsOnly)
				return;

			// function body
			if (this.screens.ContainsKey(rect.ScreenID))
			{
				if (this.bitmaps.ContainsKey(bitmapID))
				{
					lock (OpenCiv1Game.KeyboardAndMouseLock)
					{
						GBitmap screen = this.screens.GetValueByKey(rect.ScreenID);
						GBitmap bitmap = this.bitmaps.GetValueByKey(bitmapID);

						screen.DrawBitmap(rect.Left + x, rect.Top + y, bitmap, true);
					}
				}
				else
				{
					throw new Exception($"The bitmap {bitmapID} is not allocated");
				}
			}
			else
			{
				throw new Exception($"The screen {rect.ScreenID} is not allocated");
			}
		}

		public void F0_VGA_0c3e_DrawBitmapToScreen(CRectangle rect, int x, int y, GBitmap bitmap)
		{
			if (this.parent.BotsOnly)
				return;

			// function body
			if (this.screens.ContainsKey(rect.ScreenID))
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					GBitmap screen = this.screens.GetValueByKey(rect.ScreenID);

					screen.DrawBitmap(rect.Left + x, rect.Top + y, bitmap, true);
				}
			}
			else
			{
				throw new Exception($"The screen {rect.ScreenID} is not allocated");
			}
		}

		public void DrawBitmapToScreen(GBitmap bitmap, int xFrom, int yFrom, int width, int height, CRectangle dstRect, int xTo, int yTo)
		{
			// function body
			if (this.screens.ContainsKey(dstRect.ScreenID))
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					GBitmap screen = this.screens.GetValueByKey(dstRect.ScreenID);

					screen.DrawBitmap(dstRect.Left + xTo, dstRect.Top + yTo, 
						bitmap, new GRectangle(xFrom, yFrom, width, height), false);
				}
			}
			else
			{
				throw new Exception($"The screen {dstRect.ScreenID} is not allocated");
			}
		}

		public int LoadIcon(string filename)
		{
			byte[] aTemp;
			int bitmapID = -1;

			TestProbe.PictureShown(Path.GetFileName(filename));

			// optional pictures may be missing, the caller gets -1
			if (!OpenCiv1Game.ResourceExists(filename))
				return bitmapID;

			GBitmap? bitmap = GBitmap.FromPICFile($"{OpenCiv1Game.ResourcePath}{filename}", out aTemp, true);

			if (bitmap != null)
			{
				this.bitmaps.Add(this.nextBitmapID, bitmap);

				bitmapID = this.nextBitmapID;
				this.nextBitmapID++;
			}

			return bitmapID;
		}

		public byte F0_VGA_038c_GetPixel(int screenID, int x, int y)
		{
			// function body
			if (this.screens.ContainsKey(screenID))
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					return this.screens.GetValueByKey(screenID).GetPixel(x, y);
				}
			}
			else
			{
				throw new Exception($"The screen {screenID} is not allocated");
			}
		}

		public void F0_VGA_0550_SetPixel(int screenID, int x, int y, byte frontColor)
		{
			F0_VGA_0550_SetPixel(screenID, x, y, frontColor, 0);
		}

		public void F0_VGA_0550_SetPixel(int screenID, int x, int y, byte frontColor, byte pixelMode)
		{
			// function body
			if (this.screens.ContainsKey(screenID))
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					GBitmap screen = this.screens.GetValueByKey(screenID);

					screen.SetPixel(x, y, frontColor, (PixelWriteModeEnum)pixelMode);
				}
			}
			else
			{
				throw new Exception($"The screen {screenID} is not allocated");
			}
		}

		public void F0_VGA_0599_DrawLine(CRectangle rect, int x1, int y1, int x2, int y2, ushort mode)
		{
			// function body
			if (this.NoScreen)
				return;

			if (this.screens.ContainsKey(rect.ScreenID))
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					GBitmap screen = this.screens.GetValueByKey(rect.ScreenID);

					x1 += rect.Left;
					y1 += rect.Top;
					x2 += rect.Left;
					y2 += rect.Top;

					screen.DrawLine(x1, y1, x2, y2, (byte)(mode & 0xff), (PixelWriteModeEnum)((mode & 0xff00) >> 8));
				}
			}
			else
			{
				throw new Exception($"The screen {rect.ScreenID} is not allocated");
			}
		}

		private static bool IsWholeScreen(CRectangle rect, int x, int y, int width, int height)
		{
			return rect.Left + x == 0 && rect.Top + y == 0 && width == 320 && height == 200;
		}

		public void F0_VGA_040a_FillRectangle(int screenID, GRectangle rect, byte frontColor, byte pixelMode)
		{
			// function body
			if (this.NoScreen)
				return;

			if (this.screens.ContainsKey(screenID))
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					GBitmap screen = this.screens.GetValueByKey(screenID);

					// the whole screen cleared: the whole width of a wide screen, which no longer shows the map
					if (rect.X == 0 && rect.Y == 0 && rect.Width == 320 && rect.Height == 200)
					{
						rect = new GRectangle(0, 0, screen.Width, 200);
						screen.ShowsMap = false;
					}

					screen.FillRectangle(rect, frontColor, (PixelWriteModeEnum)pixelMode);
				}
			}
			else
			{
				throw new Exception($"The screen {screenID} is not allocated");
			}
		}

		public void F0_VGA_009a_ReplaceColor(CRectangle rect, int x, int y, int width, int height, byte oldColor, byte newColor)
		{
			// function body
			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				int iLeft = rect.Left + x;
				int iTop = rect.Top + y;

				if (this.screens.ContainsKey(rect.ScreenID))
				{
					this.screens.GetValueByKey(rect.ScreenID).ReplaceColor(new GRectangle(iLeft, iTop, width, height), oldColor, newColor);
				}
				else
				{
					throw new Exception($"The screen {rect.ScreenID} is not allocated");
				}
			}
		}
		#endregion

		#region Fonts
		public int F0_VGA_115d_GetCharWidth(int fontID, byte ch)
		{
			// function body
			int width = GetDrawStringSize(fontID, new string((char)ch, 1)).Width;

			return width;
		}

		public int F0_VGA_115d_GetCharWidth(int fontID, char ch)
		{
			// function body
			int width = GetDrawStringSize(fontID, new string(ch, 1)).Width;

			return width;
		}

		/// <summary>
		/// The font with this ID (the default font 1 if there is none)
		/// </summary>
		public GFont GetFont(int fontID)
		{
			return this.fonts.GetValueByKey(this.fonts.ContainsKey(fontID) ? fontID : 1);
		}

		public GSize GetDrawStringSize(int fontID, string text)
		{
			int iWidth = 0;
			int iHeight = 0;

			if (!this.fonts.ContainsKey(fontID))
			{
				fontID = 1; // default font
			}

			GFont font = this.fonts.GetValueByKey(fontID);

			for (int i = 0; i < text.Length; i++)
			{
				char ch = text[i];
				GFontChar fontCh;

				//if (i > 0)
				iWidth += font.CharacterWidthSpacing;

				if (font.Characters.ContainsKey(ch))
				{
					fontCh = font.Characters.GetValueByKey(ch);
				}
				else
				{
					// unknown char, use '?'
					fontCh = font.Characters.GetValueByKey('?');
				}
				iWidth += fontCh.Width;
				iHeight = Math.Max(iHeight, fontCh.Height + font.LineSpacing);
			}

			return new GSize(iWidth, iHeight);
		}

		public int F0_VGA_11ae_GetTextHeight(int fontID)
		{
			// function body
			int height = GetDrawStringSize(fontID, "?").Height;

			return height;
		}

		public void F0_VGA_11d7_DrawString(CRectangle rect, int x, int y, string text)
		{
			if (this.parent.BotsOnly)
				return;

			if (!this.fonts.ContainsKey(rect.FontID))
			{
				rect.FontID = 1; // default font
			}

			// function body
			GFont font = this.fonts.GetValueByKey(rect.FontID);

			if (this.screens.ContainsKey(rect.ScreenID))
			{
				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					GBitmap screen = this.screens.GetValueByKey(rect.ScreenID);
					GRectangle rect1 = new GRectangle(rect.Left + x, rect.Top + y, rect.Width, rect.Height);

					screen.DrawString(text, font, rect1, rect.FrontColor, rect.BackColor, (PixelWriteModeEnum)rect.PixelMode);

					if (TestProbe.CheckLayout && rect.ScreenID == 0)
					{
						GSize size = GetDrawStringSize(rect.FontID, text);
						TestProbe.CheckDrawnText(screen, font, text, rect1, size.Width, size.Height, rect.FrontColor, (PixelWriteModeEnum)rect.PixelMode);
					}
				}
			}
			else
			{
				throw new Exception($"The screen {rect.ScreenID} is not allocated");
			}
		}
		#endregion
	}
}
