using Avalonia.Media;
using OpenCiv1.Graphics;
using OpenCiv1.UI;

namespace OpenCiv1
{
	public class Palace
	{
		private OpenCiv1Game parent;

		private GRectangle[,,] bitmapRectangles = {
			// Level 0
			{ { new(1, 66, 50, 34), new(53, 69, 17, 31), new(85, 69, 17, 31), new(), new() }, 
				{ new(), new(), new(), new(), new() }, 
				{ new(), new(), new(), new(), new() } },
			// Level 1
			{ { new(0, 57, 52, 43), new(53, 64, 24, 36), new(78, 64, 24, 36), new(113, 47, 16, 53), new(134, 47, 16, 53) },
				{ new(160, 56, 52, 44), new(213, 66, 24, 34), new(238, 66, 24, 34), new(164, 161, 31, 39), new(196, 161, 31, 39) },
				{ new(2, 151, 48, 49), new(53, 166, 24, 34), new(78, 166, 24, 34), new(113, 149, 18, 51), new(132, 149, 18, 51) } },
			// Level 2
			{ { new(0, 36, 52, 64), new(53, 59, 24, 41), new(78, 59, 24, 41), new(109, 47, 20, 53), new(134, 47, 20, 53) },
				{ new(160, 51, 52, 49), new(213, 61, 24, 39), new(238, 61, 24, 39), new(163, 155, 32, 45), new(196, 155, 32, 45) },
				{ new(2, 126, 48, 74), new(53, 153, 24, 47), new(78, 153, 24, 47), new(113, 131, 18, 69), new(132, 131, 18, 69) } },
			// Level 3
			{ { new(0, 34, 52, 66), new(53, 52, 24, 48), new(78, 52, 24, 48), new(105, 26, 24, 74), new(134, 26, 24, 74) }, 
				{ new(160, 40, 52, 60), new(213, 58, 24, 42), new(238, 58, 24, 42), new(161, 151, 34, 49), new(196, 151, 34, 49) }, 
				{ new(2, 115, 48, 85), new(53, 139, 24, 61), new(78, 139, 24, 61), new(113, 119, 18, 81), new(132, 119, 18, 81) } },
			// Level 4
			{ { new(0, 18, 52, 82), new(53, 41, 24, 59), new(78, 41, 24, 59), new(105, 22, 24, 78), new(134, 22, 24, 78) }, 
				{ new(160, 32, 52, 68), new(213, 55, 24, 45), new(238, 55, 24, 45), new(160, 150, 35, 50), new(196, 150, 35, 50) }, 
				{ new(2, 105, 48, 95), new(53, 139, 24, 61), new(78, 139, 24, 61), new(113, 111, 18, 89), new(132, 111, 18, 89) } }};

		private GRectangle[,,] bitmapOffsets = {
			// Level 0
			{ { new(), new(), new(), new(), new() },
				{ new(), new(), new(), new(), new() },
				{ new(), new(), new(), new(), new() } },
			// Level 1
			{ { new(2, 0, -4, 0), new(), new(), new(0, 1, 0, 0), new(0, 1, 0, 0) },
				{ new(4, 0, -8, 0), new(), new(), new(0, 0, -2, 0), new(-2, 0, 0, 0) },
				{ new(), new(), new(), new(0, 1, -2, 0), new(-2, 1, 0, 0) } },
			// Level 2
			{ { new(2, 0, -4, 0), new(), new(), new(0, 1, 0, 0), new(0, 1, 0, 0) },
				{ new(2, 0, -4, 0), new(), new(), new(0, 0, -2, 0), new(-2, 0, 0, 0) },
				{ new(), new(), new(), new(0, 1, -2, 0), new(-2, 1, 0, 0) } },
			// Level 3
			{ { new(2, 0, -4, 0), new(0, 3, 0, 0), new(0, 3, 0, 0), new(0, 1, 0, 0), new(0, 1, 0, 0) },
				{ new(2, 0, -4, 0), new(), new(), new(0, 0, -3, 0), new(-3, 0, 0, 0) },
				{ new(), new(), new(), new(0, 1, -2, 0), new(-2, 1, 0, 0) }, },
			// Level 4
			{ { new(2, 0, -4, 0), new(0, 3, 0, 0), new(0, 3, 0, 0), new(0, 1, 0, 0), new(0, 1, 0, 0) },
				{ new(2, 0, -4, 0), new(), new(), new(0, 0, -3, 0), new(-4, 0, 0, 0) },
				{ new(), new(), new(), new(0, 1, -2, 0), new(-2, 1, 0, 0) } }};

		private int[,,] bitmaps = new int[5, 3, 5];

		public Palace(OpenCiv1Game parent)
		{
			this.parent = parent;

			// Bitmaps aren't loaded
			for (int i = 0; i < 5; i++)
			{
				for (int j = 0; j < 3; j++)
				{
					for (int k = 0; k < 5; k++)
					{
						bitmaps[i, j, k] = -1;
					}
				}
			}
		}

		/// <summary>
		/// Draw and upgrade chosen castle segment
		/// </summary>
		public void F17_0000_0000_UpgradePalace(int playerID)
		{
			//this.oCPU.Log.EnterBlock("F17_0000_0000()");

			// function body
			Player player = this.parent.GameData.Players[playerID];

			F17_0000_07ec_DrawPalace(player, false);

			// Instruction address 0x0000:0x006d, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);

			// Instruction address 0x0000:0x0075, size: 5
			this.parent.CommonTools.StopPaletteCycleSlots();

			// Instruction address 0x0000:0x0091, size: 5
			this.parent.CommonTools.PlayTune(this.parent.GameData.Nations[player.NationalityID].LongTune, 3);

			// Instruction address 0x0000:0x009d, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0, "CBACK.PIC", true);

			// Instruction address 0x0000:0x00bd, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);

			// Instruction address 0x0000:0x00d2, size: 5
			this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*PALACE"), 20, 16, true, false, true);

			// Instruction address 0x0000:0x00fa, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);

			// Instruction address 0x0000:0x011a, size: 5
			//this.oParent.Graphics.F0_VGA_07d8_DrawImage(this.oParent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.oParent.Var_19d4_Screen1_Rectangle, 0, 0);

			this.parent.Var_db38 = 1;

			// Instruction address 0x0000:0x0134, size: 5
			this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox("Which section shall we improve?", 40, 16, true, false, true);

			bool canUpgradePalace = false;

			for (int i = 1; i < 8; i++)
			{
				if (player.PalaceLevels[i] < 4 && (player.PalaceLevels[i - 1] > 0 || player.PalaceLevels[i] >= 0 || player.PalaceLevels[i + 1] > 0))
				{
					// Instruction address 0x0000:0x01ae, size: 5
					this.parent.DrawTools.DrawStringWithShadow($"{i}", i * 48 - 36, 144, 14);

					canUpgradePalace = true;
				}
			}

			for (int i = 0; i < 3; i++)
			{
				if (player.PalaceLevels[9 + i] < 3)
				{
					// Instruction address 0x0000:0x0209, size: 5
					this.parent.DrawTools.DrawStringWithShadow($"{(char)('A' + i)}", i * 120 + 40, 160, 14);

					canUpgradePalace = true;
				}
			}

			if (canUpgradePalace)
			{
				int selectedPalaceSection;

				while (true)
				{
					MouseEvent mouseEvent = this.parent.GetMouseEvent();

					if (mouseEvent.Buttons == MouseButtonsEnum.None && this.parent.kbhit() == 0) continue;

					if (this.parent.kbhit() != 0)
					{
						// Instruction address 0x0000:0x02a0, size: 5
						selectedPalaceSection = this.parent.CommonTools.GetNavigationKey();

						#region For debugging, clear and redraw palace
						/*if (selectedPalaceSection == 'c' || selectedPalaceSection == 'C')
						{
							player.PalaceBuildCount = 0;

							for (int i = 0; i < 12; i++)
							{
								player.PalaceLevels[i] = (short)(((i > 2 && i < 6) || i > 8) ? 0 : -1);
								player.PalaceTypes[i] = 0;
							}

							F17_0000_07ec_DrawPalace(player, false);
							
							this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);

							for (int i = 1; i < 8; i++)
							{
								if (player.PalaceLevels[i] < 4 && (player.PalaceLevels[i - 1] > 0 || player.PalaceLevels[i] >= 0 || player.PalaceLevels[i + 1] > 0))
								{
									// Instruction address 0x0000:0x01ae, size: 5
									this.parent.DrawTools.DrawStringWithShadow($"{i}", i * 48 - 36, 144, 14);
								}
							}

							for (int i = 0; i < 3; i++)
							{
								if (player.PalaceLevels[9 + i] < 3)
								{
									// Instruction address 0x0000:0x0209, size: 5
									this.parent.DrawTools.DrawStringWithShadow($"{(char)('A' + i)}", i * 120 + 40, 160, 14);
								}
							}

							continue;
						}

						if (selectedPalaceSection == 'd' || selectedPalaceSection == 'D')
						{
							F17_0000_07ec_DrawPalace(player, false);

							this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);

							for (int i = 1; i < 8; i++)
							{
								if (player.PalaceLevels[i] < 4 && (player.PalaceLevels[i - 1] > 0 || player.PalaceLevels[i] >= 0 || player.PalaceLevels[i + 1] > 0))
								{
									// Instruction address 0x0000:0x01ae, size: 5
									this.parent.DrawTools.DrawStringWithShadow($"{i}", i * 48 - 36, 144, 14);
								}
							}

							for (int i = 0; i < 3; i++)
							{
								if (player.PalaceLevels[9 + i] < 3)
								{
									// Instruction address 0x0000:0x0209, size: 5
									this.parent.DrawTools.DrawStringWithShadow($"{(char)('A' + i)}", i * 120 + 40, 160, 14);
								}
							}

							continue;
						}*/
						#endregion

						if (selectedPalaceSection < '8')
						{
							selectedPalaceSection -= '0';
						}
						else
						{
							selectedPalaceSection -= 'X';
						}

						if (selectedPalaceSection < 1 || selectedPalaceSection > 11) continue;
					}
					else
					{
						if (mouseEvent.Position.Y >= 154)
						{
							selectedPalaceSection = mouseEvent.Position.X / 107 + 9;
						}
						else
						{
							selectedPalaceSection = (mouseEvent.Position.X + 12) / 48 + 1;
						}
					}

					if (player.PalaceLevels[selectedPalaceSection] > 3 || (selectedPalaceSection > 8 && player.PalaceLevels[selectedPalaceSection] > 2))
						continue;

					break;
				}

				if (selectedPalaceSection < 9)
				{
					for (; selectedPalaceSection < 4; selectedPalaceSection++)
					{
						if (player.PalaceLevels[selectedPalaceSection + 1] > 0 || player.PalaceLevels[selectedPalaceSection] != -1)
						{
							break;
						}
					}

					for (; selectedPalaceSection > 4; selectedPalaceSection--)
					{
						if (player.PalaceLevels[selectedPalaceSection - 1] > 0 || player.PalaceLevels[selectedPalaceSection] != -1)
						{
							break;
						}
					}
				}

				// Instruction address 0x0000:0x032b, size: 5
				this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);

				// Instruction address 0x0000:0x0347, size: 5
				int newPalaceLevel = this.parent.CommonTools.CheckValueRange(player.PalaceLevels[selectedPalaceSection] + 1, 1, 4);
				int newPalaceSectionType = -1;

				if (selectedPalaceSection < 9)
				{
					// Determine first and last palace piece
					int minimumIndex = 0;
					int maximumIndex = 8;

					while (player.PalaceLevels[minimumIndex] == -1)
					{
						minimumIndex++;
					}

					while (player.PalaceLevels[maximumIndex] == -1)
					{
						maximumIndex--;
					}

					// Readjust minimum and maximum based on a selectedPalaceSection
					if (selectedPalaceSection < minimumIndex)
					{
						minimumIndex = selectedPalaceSection;
					}

					if (selectedPalaceSection > maximumIndex)
					{
						maximumIndex = selectedPalaceSection;
					}

					LoadPalaceBitmaps();

					// Instruction address 0x0000:0x03fd, size: 5
					this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 16, 2, 288, 112, 9);

					// Instruction address 0x0000:0x0415, size: 5
					this.parent.DrawTools.DrawCenteredStringToScreen0("Select section type", 160, 3, 15);

					int yMedian = 110;

					// Draw three distinct styles to upgrade palace section to
					for (int i = 0; i < 3; i++)
					{
						int xPosition = 20 + i * 100;

						// Instruction address 0x0000:0x043e, size: 5
						this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, xPosition, 10, 80, 102, 1);

						xPosition += 40;

						if (selectedPalaceSection < 4)
						{
							if (selectedPalaceSection == minimumIndex)
							{
								if (minimumIndex > 1)
								{
									// grab tower piece
									int bitmapID = this.bitmaps[newPalaceLevel, i, 3];
									GBitmap bitmap = this.parent.Graphics.Bitmaps.GetValueByKey(bitmapID);
									GRectangle rect = bitmapOffsets[newPalaceLevel, i, 3];

									// grab inner piece
									int bitmapID1 = this.bitmaps[newPalaceLevel, i, 1];
									GBitmap bitmap1 = this.parent.Graphics.Bitmaps.GetValueByKey(bitmapID1);
									GRectangle rect1 = bitmapOffsets[newPalaceLevel, i, 1];

									xPosition -= ((bitmap.Width + rect.Right) + (bitmap1.Width + rect1.Left)) / 2;

									this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, 
										xPosition, yMedian - bitmap.Height + rect.Bottom, bitmapID);

									xPosition += bitmap.Width + rect.Right + rect1.Left;

									this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
										xPosition, yMedian - bitmap1.Height + rect1.Bottom, bitmapID1);
								}
								else
								{
									// grab tower piece
									int bitmapID = this.bitmaps[newPalaceLevel, i, 3];
									GBitmap bitmap = this.parent.Graphics.Bitmaps.GetValueByKey(bitmapID);
									GRectangle rect = bitmapOffsets[newPalaceLevel, i, 3];

									this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
										xPosition - bitmap.Width / 2,
										yMedian - bitmap.Height + rect.Bottom, bitmapID);
								}
							}
							else
							{
								// We can have shadow here, but we don't have to worry about that in selection menu
								if (minimumIndex > 1)
								{
									// grab inner piece
									int bitmapID = this.bitmaps[newPalaceLevel, i, 2];
									GBitmap bitmap = this.parent.Graphics.Bitmaps.GetValueByKey(bitmapID);
									GRectangle rect = bitmapOffsets[newPalaceLevel, i, 2];

									this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
										xPosition - bitmap.Width / 2,
										yMedian - bitmap.Height + rect.Bottom, bitmapID);
								}
								else
								{
									// grab inner piece
									int bitmapID = this.bitmaps[newPalaceLevel, i, 2];
									GBitmap bitmap = this.parent.Graphics.Bitmaps.GetValueByKey(bitmapID);
									GRectangle rect = bitmapOffsets[newPalaceLevel, i, 2];

									xPosition -= bitmap.Width + rect.Width;

									this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
										xPosition,
										yMedian - bitmap.Height + rect.Bottom, bitmapID);

									xPosition += bitmap.Width + rect.Right + rect.Left;

									this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
										xPosition,
										yMedian - bitmap.Height + rect.Bottom, bitmapID);
								}
							}
						}
						else if (selectedPalaceSection > 4)
						{
							if (selectedPalaceSection == maximumIndex)
							{
								if (maximumIndex < 7)
								{
									// grab inner piece
									int bitmapID = this.bitmaps[newPalaceLevel, i, 2];
									GBitmap bitmap = this.parent.Graphics.Bitmaps.GetValueByKey(bitmapID);
									GRectangle rect = bitmapOffsets[newPalaceLevel, i, 2];

									// grab tower piece
									int bitmapID1 = this.bitmaps[newPalaceLevel, i, 4];
									GBitmap bitmap1 = this.parent.Graphics.Bitmaps.GetValueByKey(bitmapID1);
									GRectangle rect1 = bitmapOffsets[newPalaceLevel, i, 4];

									xPosition -= ((bitmap.Width + rect.Right) + (bitmap1.Width + rect1.Left)) / 2;

									this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
										xPosition, yMedian - bitmap.Height + rect.Bottom, bitmapID);

									xPosition += bitmap.Width + rect.Right + rect1.Left;

									this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
										xPosition, yMedian - bitmap1.Height + rect1.Bottom, bitmapID1);
								}
								else
								{
									// grab tower piece
									int bitmapID = this.bitmaps[newPalaceLevel, i, 4];
									GBitmap bitmap = this.parent.Graphics.Bitmaps.GetValueByKey(bitmapID);
									GRectangle rect = bitmapOffsets[newPalaceLevel, i, 4];

									this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
										xPosition - bitmap.Width / 2,
										yMedian - bitmap.Height + rect.Bottom, bitmapID);
								}
							}
							else
							{
								// We can have shadow here, but we don't have to worry about that in selection menu
								if (maximumIndex < 7)
								{
									// grab inner piece
									int bitmapID = this.bitmaps[newPalaceLevel, i, 2];
									GBitmap bitmap = this.parent.Graphics.Bitmaps.GetValueByKey(bitmapID);
									GRectangle rect = bitmapOffsets[newPalaceLevel, i, 2];

									this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
										xPosition - bitmap.Width / 2,
										yMedian - bitmap.Height + rect.Bottom, bitmapID);
								}
								else
								{
									// grab inner piece
									int bitmapID = this.bitmaps[newPalaceLevel, i, 2];
									GBitmap bitmap = this.parent.Graphics.Bitmaps.GetValueByKey(bitmapID);
									GRectangle rect = bitmapOffsets[newPalaceLevel, i, 2];

									xPosition -= bitmap.Width + rect.Width;

									this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
										xPosition,
										yMedian - bitmap.Height + rect.Bottom, bitmapID);

									xPosition += bitmap.Width + rect.Right + rect.Left;

									this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
										xPosition,
										yMedian - bitmap.Height + rect.Bottom, bitmapID);
								}
							}
						}
						else
						{
							int centerBitmapID = this.bitmaps[newPalaceLevel, i, 0];
							GBitmap centerBitmap = this.parent.Graphics.Bitmaps.GetValueByKey(centerBitmapID);
							GRectangle centerRect = bitmapOffsets[newPalaceLevel, i, 0];

							this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, 
								xPosition - ((centerBitmap.Width + centerRect.Width) / 2 + centerRect.Left),
								yMedian - centerBitmap.Height + centerRect.Bottom, centerBitmapID);
						}

						// Instruction address 0x0000:0x057b, size: 5
						this.parent.DrawTools.DrawStringWithShadow($"{i + 1}", 56 + i * 100, 12, 15);
					}

					// Instruction address 0x0000:0x06be, size: 5
					this.parent.CommonTools.ClearKeyboardAndMouseEvents();

					while (true)
					{
						MouseEvent mouseEvent = this.parent.GetMouseEvent();

						if (mouseEvent.Buttons == MouseButtonsEnum.None && this.parent.kbhit() == 0) continue;

						if (this.parent.kbhit() != 0)
						{
							// Instruction address 0x0000:0x06f5, size: 5
							newPalaceSectionType = this.parent.CommonTools.GetNavigationKey() - '1';

							if (newPalaceSectionType < 0 || newPalaceSectionType > 2) continue;
						}
						else
						{
							newPalaceSectionType = mouseEvent.Position.X / 107;
						}

						break;
					}

					FreePalaceBitmaps();

					F17_0000_07ec_DrawPalace(player, false);

					// Instruction address 0x0000:0x073f, size: 5
					this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
				}

				player.PalaceLevels[selectedPalaceSection] = (short)newPalaceLevel;
				player.PalaceTypes[selectedPalaceSection] = (short)newPalaceSectionType;

				F17_0000_07ec_DrawPalace(player, false);

				// Instruction address 0x0000:0x0788, size: 5
				this.parent.CommonTools.ClearKeyboardAndMouseEvents();

				// Instruction address 0x0000:0x0780, size: 5
				this.parent.Graphics.F0_VGA_06b7_DrawScreenToScreen0WithEffect(1);

				// Instruction address 0x0000:0x078d, size: 5
				this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();
			}

			// Instruction address 0x0000:0x07a1, size: 5
			this.parent.CommonTools.PlayTune(1, 0);

			// Instruction address 0x0000:0x07dc, size: 5
			this.parent.GameEngine.F0_1238_1b44_RedrawMapWithBlankingEffect();
		}

		/// <summary>
		/// Draw castle
		/// </summary>
		/// <param name="flag"></param>
		public void F17_0000_07ec_DrawPalace(int playerID, bool flag)
		{
			F17_0000_07ec_DrawPalace(this.parent.GameData.Players[playerID], flag);
		}

		/// <summary>
		/// Draw castle
		/// </summary>
		/// <param name="flag"></param>
		public void F17_0000_07ec_DrawPalace(Player player, bool flag)
		{
			//this.oCPU.Log.EnterBlock($"F17_0000_07ec({flag})");

			// function body
			this.parent.Var_aa_Screen0_Rectangle.ScreenID = 1;

			if (flag)
			{
				// Instruction address 0x0000:0x089f, size: 5
				this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "SAD.PIC", false);
			}
			else
			{
				// Instruction address 0x0000:0x089f, size: 5
				this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "CBACK.PIC", false);
			}

			// Draw earth, gravel, stone or marble path
			if (player.PalaceLevels[10] > 0)
			{
				// Instruction address 0x0000:0x08d8, size: 5
				this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 135, $"CBACKS{(char)('0' + player.PalaceLevels[10])}.PIC", false);
			}

			// Instruction address 0x0000:0x0915
			DrawPalaceBuilding(player);

			// Draw grass, hedge, trees or statues
			if (player.PalaceLevels[9] != 0 || player.PalaceLevels[11] != 0)
			{
				if (player.PalaceLevels[9] != 0)
				{
					// Instruction address 0x0000:0x0c0b, size: 5
					int bitmapID = this.parent.ImageTools.F0_2fa1_044c_LoadIcon($"CBRUSH{(char)('.' + (player.PalaceLevels[9] * 2))}.PIC");

					// Instruction address 0x0000:0x0c2e, size: 5
					this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
						0, ((player.PalaceLevels[9] <= 1) ? 105 : 94), bitmapID);

					this.parent.Graphics.FreeResource(bitmapID, "DrawPalace 3");
				}

				if (player.PalaceLevels[11] != 0)
				{
					// Instruction address 0x0000:0x0c4b, size: 5
					int bitmapID = this.parent.ImageTools.F0_2fa1_044c_LoadIcon($"CBRUSH{(char)('/' + (player.PalaceLevels[11] * 2))}.PIC");

					// Instruction address 0x0000:0x0c6f, size: 5
					this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
						184, ((player.PalaceLevels[11] <= 1) ? 105 : 94), bitmapID);

					this.parent.Graphics.FreeResource(bitmapID, "DrawPalace 3");
				}
			}

			this.parent.Var_aa_Screen0_Rectangle.ScreenID = 0;

			if (flag)
			{
				if (this.parent.Var_deba > 7)
				{
					// Instruction address 0x0000:0x0cb9, size: 5
					this.parent.CommonTools.TransformPaletteToColor(5, Color.FromRgb(0, 0, 0));
				}

				// Instruction address 0x0000:0x0cd4, size: 5
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);

				// Instruction address 0x0000:0x0ce0, size: 5
				this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0, "SAD.PIC", true);
			}
		}

		// The original's palace building (CIV.EXE overlay 17, 0x0915-0x0a96 and the routines at 0x0cfe, 0x0e2f and
		// 0x0e95): each part's pieces are chosen by its neighbours, cut from CASTLE<level>.PIC whole (99 pixels high) and
		// drawn left to right, each a fixed width on from the one before and at the height its level, style and piece give.

		// the widths the drawing steps on by: the centre, a wall piece (a part between two others has two), an edge and the
		// right edge (the original's DS:0x4adc-0x4ae4)
		private const int CentreWidth = 48;
		private const int InnerWidth = 24;
		private const int EdgeWidth = 25;
		private const int RightEdgeWidth = 25;

		// the pieces' heights over 36, by level (15 a level), style (5 a style) and piece (the original's table at DS:0x4ae6;
		// the file holds its level 0 three bytes on, as it does the widths: only the first style can be at level 0)
		private static readonly sbyte[] PieceHeights = {
			1, 1, 1, 1, 1, 40, 8, -78, 0, 10, 0, -80, 0, 0, 0,
			1, 0, 0, 2, 2, 1, 0, 0, 1, 1, 1, 0, 0, 2, 2,
			1, 0, 0, 2, 2, 1, 0, 0, 1, 1, 1, 0, 0, 2, 2,
			1, 3, 3, 2, 2, 1, 0, 0, 1, 1, 1, 0, 0, 2, 2,
			1, 3, 3, 2, 2, 1, 0, 0, 1, 1, 1, 0, 0, 2, 2,
		};

		// each part's two pieces (-1 none): 0 the centre, 1 and 2 walls (with and without the step down of a lower part
		// beside), 3 a left tower, 4 a right tower
		private readonly sbyte[,] pieceKinds = new sbyte[9, 2];
		private readonly int[,] pieces = new int[9, 2];

		private static int PartPosition(Player player, int part)
		{
			// 0 the left edge, 1 between two others, 2 the centre, 3 the right edge (as the original: parts 1 and 7 are
			// always edges)
			if (part < 4)
				return (part == 1 || player.PalaceLevels[part - 1] == -1) ? 0 : 1;

			if (part > 4)
				return (part == 7 || player.PalaceLevels[part + 1] == -1) ? 3 : 1;

			return 2;
		}

		/// <summary>
		/// Chooses the pieces of a part of the palace (the original's 0x0cfe, with its second argument 1)
		/// </summary>
		private void ChoosePieces(Player player, int part)
		{
			short[] levels = player.PalaceLevels;

			switch (PartPosition(player, part))
			{
				case 0:
					this.pieceKinds[part, 0] = 3;

					if (part == 3)
					{
						this.pieceKinds[part, 1] = (sbyte)((levels[part] != 0) ? 1 : 2);
					}
					break;

				case 1:
					this.pieceKinds[part, 0] = (sbyte)((levels[part - 1] > levels[part] || part == 5 || levels[part - 2] == -1) ? 1 : 2);
					this.pieceKinds[part, 1] = 2;
					break;

				case 2:
					this.pieceKinds[part, 0] = 0;
					break;

				case 3:
					if (part == 5)
					{
						this.pieceKinds[part, 0] = 1;
					}

					this.pieceKinds[part, 1] = 4;
					break;
			}
		}

		/// <summary>
		/// Where a piece (see pieceKinds) of a style is in a castle picture, with all the room above it
		/// </summary>
		private static GRectangle PieceRectangle(int style, int kind)
		{
			int x = (style & 1) * 160;
			int y = (style & 2) * 50 + 1;

			return kind switch
			{
				0 => new(x, y, 52, 99),
				1 => new(x + 53, y, 24, 99),
				2 => new(x + 78, y, 24, 99),
				// the second style's towers stand apart, below
				3 => (style == 1) ? new(160, 101, 35, 99) : new(x + 103, y, 28, 99),
				_ => (style == 1) ? new(196, 101, 35, 99) : new(x + 132, y, 27, 99)
			};
		}

		/// <summary>
		/// A rectangle of a picture without the empty columns and rows at its edges
		/// </summary>
		private static GRectangle WithoutEmptyEdges(GBitmap picture, GRectangle rect)
		{
			int left = rect.Right;
			int right = rect.Left;
			int top = rect.Bottom;
			int bottom = rect.Top;

			for (int y = rect.Top; y < rect.Bottom; y++)
			{
				for (int x = rect.Left; x < rect.Right; x++)
				{
					if (picture.Pixels[(y * picture.Width) + x] != 0)
					{
						left = Math.Min(left, x);
						right = Math.Max(right, x + 1);
						top = Math.Min(top, y);
						bottom = Math.Max(bottom, y + 1);
					}
				}
			}

			return (left < right) ? new GRectangle(left, top, right - left, bottom - top) : rect;
		}

		/// <summary>
		/// Cuts the palace's pieces from the castle pictures of the levels in use (the original's 0x0e95)
		/// </summary>
		private void CutPieces(Player player)
		{
			for (int level = 0; level < 5; level++)
			{
				if (!Enumerable.Range(0, 9).Any(i => player.PalaceLevels[i] == level))
					continue;

				GBitmap? castle = GBitmap.FromPICFile(OpenCiv1Game.ResourcePath + OpenCiv1Game.GetDOSFileName($"CASTLE{(char)('0' + level)}.PIC"), true);

				if (castle == null)
					continue;

				for (int part = 1; part < 8; part++)
				{
					if (player.PalaceLevels[part] != level)
						continue;

					int style = player.PalaceTypes[part];

					for (int piece = 0; piece < 2; piece++)
					{
						if (this.pieceKinds[part, piece] < 0)
							continue;

						GRectangle rect = PieceRectangle(style, this.pieceKinds[part, piece]);

						this.pieces[part, piece] = this.parent.Graphics.BitmapToBitmap(castle, rect.X, rect.Y, rect.Width, rect.Height);
					}
				}
			}
		}

		/// <summary>
		/// Draws a piece of a part of the palace (the original's 0x0e2f)
		/// </summary>
		private void DrawPiece(Player player, int level, int part, int x, int y, int piece)
		{
			int bitmapID = this.pieces[part, piece];

			if (bitmapID < 0)
				return;

			int height = PieceHeights[level * 15 + player.PalaceTypes[part] * 5 + this.pieceKinds[part, piece]];

			this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, x, y + height + level, bitmapID);
		}

		/// <summary>
		/// Draws the palace's building, parts 1 to 7, as the original does
		/// </summary>
		private void DrawPalaceBuilding(Player player)
		{
			short[] levels = player.PalaceLevels;
			short[] styles = player.PalaceTypes;

			for (int part = 0; part < 9; part++)
			{
				this.pieceKinds[part, 0] = -1;
				this.pieceKinds[part, 1] = -1;
				this.pieces[part, 0] = -1;
				this.pieces[part, 1] = -1;
			}

			for (int part = 1; part < 8; part++)
			{
				if (levels[part] != -1)
				{
					ChoosePieces(player, part);
				}
			}

			CutPieces(player);

			int x = 16;
			int y = 36;

			if (levels[2] == -1)
			{
				x -= 24;
			}

			if (styles[4] == 1)
			{
				x++;
			}

			int last = 8;

			while (levels[last] == -1)
			{
				last--;
			}

			int leftEdge = 0;

			for (int part = 1; part < 8; part++)
			{
				int level = levels[part];

				if (level == -1)
				{
					x += 48;
					continue;
				}

				switch (PartPosition(player, part))
				{
					case 0:
						if (part == 3)
						{
							DrawPiece(player, level, part, x + EdgeWidth, y, 1);
						}

						if (styles[part] != 1 || part == 3)
						{
							DrawPiece(player, level, part, x, y, 0);
						}

						x += EdgeWidth;

						if (part == 3)
						{
							x += InnerWidth;
						}

						leftEdge = part;
						break;

					case 1:
						// a tower of the same style just outside is drawn again, in front of this part's wall
						if (leftEdge + 1 == part && styles[part] == styles[leftEdge])
						{
							DrawPiece(player, level, leftEdge, x + InnerWidth - 17, y - 2, 0);
						}

						if (last - 1 == part && styles[part] == styles[last])
						{
							DrawPiece(player, level, last, x + InnerWidth - 17, y - 2, 1);
						}

						DrawPiece(player, level, part, x, y, 0);
						x += InnerWidth;
						DrawPiece(player, level, part, x, y, 1);
						x += InnerWidth;
						break;

					case 2:
						if (styles[4] == 1)
						{
							x--;
						}

						DrawPiece(player, level, part, x - 2, y, 0);
						x += CentreWidth;

						if (styles[4] == 1)
						{
							x--;
						}
						break;

					case 3:
						if (part == 5)
						{
							DrawPiece(player, level, part, x, y, 0);
							x += InnerWidth;
						}

						if (styles[part] == 1 && levels[part - 1] > levels[part])
						{
							DrawPiece(player, level, part, x - 3, y + levels[part - 1] - levels[part] + 1, 1);
						}
						else
						{
							DrawPiece(player, level, part, x - ((styles[part] == 1) ? 3 : 2), y, 1);
						}

						x += RightEdgeWidth;
						break;
				}
			}

			// the left edge's tower of the second style, drawn again over its neighbour
			if (styles[leftEdge] == 1 && leftEdge != 3)
			{
				DrawPiece(player, levels[leftEdge], leftEdge, 48 * leftEdge - 36, y + levels[leftEdge + 1] - levels[leftEdge], 0);
			}

			for (int part = 0; part < 9; part++)
			{
				for (int piece = 0; piece < 2; piece++)
				{
					if (this.pieces[part, piece] != -1)
					{
						this.parent.Graphics.FreeResource(this.pieces[part, piece], "DrawPalaceBuilding");
						this.pieces[part, piece] = -1;
					}
				}
			}
		}

		/// <summary>
		/// Load Palace bitmaps
		/// </summary>
		private void LoadPalaceBitmaps()
		{
			//this.oCPU.Log.EnterBlock($"F17_0000_0e95({param1}, {param2})");

			// function body
			for (int i = 0; i < 5; i++)
			{
				GBitmap? palace = GBitmap.FromPICFile(OpenCiv1Game.ResourcePath + OpenCiv1Game.GetDOSFileName($"CASTLE{(char)('0' + i)}.PIC"), true);

				if (palace != null)
				{
					bool isReplacement = CustomAssets.HasReplacement($"CASTLE{i}.PIC");

					for (int j = 0; j < 3; j++)
					{
						for (int k = 0; k < 5; k++)
						{
							GRectangle rect = this.bitmapRectangles[i, j, k];

							// the original's pieces fit their boxes exactly; those of a replacement picture may be taller or wider
							// (and stand side by side on the ground as they are)
							if (isReplacement && i > 0)
							{
								rect = WithoutEmptyEdges(palace, PieceRectangle(j, k));
								this.bitmapOffsets[i, j, k] = new GRectangle();
							}

							this.bitmaps[i, j, k] = this.parent.Graphics.BitmapToBitmap(palace, rect.X, rect.Y, rect.Width, rect.Height);
						}
					}
				}
			}
		}

		/// <summary>
		/// Frees Palace bitmaps and releases memory
		/// </summary>
		private void FreePalaceBitmaps()
		{
			for (int i = 0; i < 5; i++)
			{
				for (int j = 0; j < 3; j++)
				{
					for (int k = 0; k < 5; k++)
					{
						if (this.bitmaps[i, j, k] != -1)
						{
							this.parent.Graphics.FreeResource(this.bitmaps[i, j, k], "FreePalaceBitmaps()");

							this.bitmaps[i, j, k] = -1;
						}
					}
				}
			}
		}
	}
}
