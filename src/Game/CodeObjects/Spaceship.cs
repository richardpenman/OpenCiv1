using OpenCiv1.Graphics;
using OpenCiv1.UI;
using System.Diagnostics;
using System.Text;

namespace OpenCiv1
{
	public class Spaceship
	{
		private OpenCiv1Game parent;

		private GBitmap?[] spaceshipBitmaps = new GBitmap?[9]; // 0x682a + 10 * 2 - 1 = 0x683d
		private int[] Array_683e = new int[20];
		private int[] Array_6852 = new int[20];
		private int[] Array_6866 = new int[20];
		private int[] Array_687a = new int[3];
		private int[] Array_dea2 = new int[9];

		public Spaceship(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		/// <summary>
		/// Init and load Spaceship resources
		/// </summary>
		public void F18_0000_0000_LoadAndInitSpaceshipResources()
		{
			if (this.parent.BotsOnly)
				return;

			// this.oCPU.Log.EnterBlock("F18_0000_0000()");

			// function body
			// Instruction address 0x0000:0x000c, size: 5
			this.parent.CommonTools.StopPaletteCycleSlots();

			// Instruction address 0x0000:0x0038, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);

			// Instruction address 0x0000:0x0048, size: 5
			GBitmap? docker = GBitmap.FromPICFile(OpenCiv1Game.ResourcePath + "DOCKER.PIC", true);

			if (docker == null)
				throw new Exception("Can't load resource 'DOCKER.PIC'");

			this.parent.Graphics.SetPaletteFromBitmap(docker);

			for (int i = 0; i < 9; i++)
			{
				this.spaceshipBitmaps[i] = docker.ToNewBitmap(
					this.parent.GameData.SpaceshipParts[i].Rectangle.X,
					this.parent.GameData.SpaceshipParts[i].Rectangle.Y,
					this.parent.GameData.SpaceshipParts[i].Rectangle.Width,
					this.parent.GameData.SpaceshipParts[i].Rectangle.Height);
			}

			for (int i = 0; i < 20; i++)
			{
				this.Array_683e[i] = this.parent.GameRNG.Next(240);
				this.Array_6852[i] = this.parent.GameRNG.Next(192) + 8;
				this.Array_6866[i] = 0;
			}

			// Instruction address 0x0000:0x00e0, size: 5
			this.parent.CommonTools.AddPaletteCycleSlot(1, 30, 208, 223);

			// Instruction address 0x0000:0x00f8, size: 5
			this.parent.CommonTools.AddPaletteCycleSlot(2, 11, 192, 207);

			// Instruction address 0x0000:0x0110, size: 5
			this.parent.CommonTools.AddPaletteCycleSlot(3, 20, 224, 239);

			// Instruction address 0x0000:0x0128, size: 5
			this.parent.CommonTools.AddPaletteCycleSlot(4, 8, 144, 159);

			// Instruction address 0x0000:0x0140, size: 5
			this.parent.CommonTools.AddPaletteCycleSlot(5, 150, 128, 129);

			for (int i = 1; i < 6; i++)
			{
				// Instruction address 0x0000:0x0157, size: 5
				this.parent.CommonTools.StartPaletteCycleSlot(i);
			}
		}

		/// <summary>
		/// Release spaceship resources and restore default palette and cycle slots
		/// </summary>
		public void F18_0000_016d_ReleaseSpaceshipResourcesAndRestoreDefaults()
		{
			if (this.parent.BotsOnly)
				return;

			//this.oCPU.Log.EnterBlock("F18_0000_016d()");

			for (int i = 0; i < this.spaceshipBitmaps.Length; i++)
			{
				this.spaceshipBitmaps[i] = null;
			}

			for (int i = 1; i < 6; i++)
			{
				// Instruction address 0x0000:0x0192, size: 5
				this.parent.CommonTools.StopPaletteCycleSlot(i);
			}

			/*
			// Instruction address 0x0000:0x01f8, size: 5
			this.oParent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0,
				$"BACK{((int)this.oParent.GameData.Players[this.oParent.GameData.HumanPlayerID].GovernmentType / 2)}" +
					$"{(this.oParent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(this.oParent.GameData.HumanPlayerID, TechnologyAdvanceEnum.Invention) ? "M" : "A")}.PAL", 
				0xc1d6)

			// Instruction address 0x0000:0x0208, size: 5
			this.oParent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0, "SP256.PAL", 0xc5be);

			// Instruction address 0x0000:0x021c, size: 5
			this.oParent.CAPI.memcpy(0xc744, 0xc35c, 384); // 384 / 3 = 128; 0xc35c - 0xc1d6 = 0x186 (390); 390 - 6 = 384 / 3 = 128

			// Instruction address 0x0000:0x0243, size: 5
			this.oParent.Graphics.F0_VGA_0162_SetColorsFromColorStruct(0xc5be); */

			byte[] palette;

			// Instruction address 0x0000:0x01f8, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0,
				$"BACK{((int)this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].GovernmentType / 2)}" +
					$"{(this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(this.parent.GameData.HumanPlayerID, TechnologyAdvanceEnum.Invention) ? "M" : "A")}.PAL", 
				out palette);

			byte[] palette1;

			// Instruction address 0x0000:0x0208, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0, "SP256.PAL", out palette1);

			for (int i = 6; i < 6 + (128 * 3); i++)
			{
				palette[i] = palette1[i];
			}

			// Instruction address 0x0000:0x0237, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);

			// Instruction address 0x0000:0x0243, size: 5
			this.parent.Graphics.F0_VGA_0162_SetColorsFromColorStruct(palette);
			
			// Instruction address 0x0000:0x024b, size: 5
			this.parent.CommonTools.AddDefaultPaletteCycleSlots();

			// Instruction address 0x0000:0x0250, size: 5
			this.parent.GameEngine.F0_1238_1b44_RedrawMapWithBlankingEffect();
		}

		/// <summary>
		/// Shows the spaceship dialog
		/// </summary>
		/// <param name="playerID"></param>
		/// <param name="travelAnimationCount"></param>
		/// <param name="enableLaunch"></param>
		/// <returns></returns>
		private int F18_0000_0259_ShowSpaceshipDialog(int playerID, int travelAnimationCount, bool enableLaunch)
		{
			//this.oCPU.Log.EnterBlock($"F18_0000_0259({playerID}, {param2}, {param3})");

			// function body
			bool showSpacheshipDetails = !this.parent.BotsOnly && (playerID == this.parent.GameData.HumanPlayerID || this.parent.GameData.GameSettingFlags.EnemyMoves);

			if (showSpacheshipDetails)
			{
				// Instruction address 0x0000:0x0299, size: 5
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);

				// Instruction address 0x0000:0x02ba, size: 5
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 8, this.parent.Array_1946_PlayerColours[playerID]);

				// Instruction address 0x0000:0x031d, size: 5
				this.parent.DrawTools.DrawCenteredStringToScreen0($"{this.parent.GameData.Players[playerID].Nationality} " +
					$"SpaceShip: {this.parent.GameData.Players[playerID].Nationality.Substring(0, 1)}.S.S. " +
					$"{this.parent.GameData.Players[playerID].Name}", 160, 1, 0);
			}

			for (int i = 0; i < 9; i++)
			{
				this.Array_dea2[i] = 0;
			}

			for (int i = 0; i < this.parent.GameData.SpaceshipCells.Length; i++)
			{
				int cellX = this.parent.GameData.SpaceshipCells[i].X;
				int cellY = this.parent.GameData.SpaceshipCells[i].Y;
				int cellType = this.parent.GameData.Players[playerID].SpaceshipData[cellX, cellY];

				if (cellType != -1)
				{
					if (showSpacheshipDetails)
					{
						GBitmap? bitmap = this.spaceshipBitmaps[cellType];

						if (bitmap != null)
						{
							// Instruction address 0x0000:0x03af, size: 5
							this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
								(cellX * 16) - 16, (cellY * 16) + 8, bitmap);
						}
					}

					int xSize = (cellType < 6 && cellType != 3) ? 1 : 2;
					int ySize = (cellType < 6) ? 1 : 2;
					// (as the original: a structure counts by itself; any other part only beside a structure)
					int validCellCount = (cellType < 3) ? 1 : 0;

					for (int j = 0; j < xSize; j++)
					{
						for (int k = 0; k < ySize; k++)
						{
							validCellCount += F18_0000_0c11_ValidateSpaceShipData(playerID, cellX + j + 1, cellY + k);
							validCellCount += F18_0000_0c11_ValidateSpaceShipData(playerID, cellX + j - 1, cellY + k);
							validCellCount += F18_0000_0c11_ValidateSpaceShipData(playerID, cellX + j, cellY + k + 1);
							validCellCount += F18_0000_0c11_ValidateSpaceShipData(playerID, cellX + j, cellY + k - 1);
						}
					}

					if (validCellCount != 0)
					{
						this.Array_dea2[cellType]++;
					}
					else
					{
						if (showSpacheshipDetails)
						{
							// Instruction address 0x0000:0x04a6, size: 5
							this.parent.DrawTools.DrawRectangle((cellX * 16) - 16, (cellY * 16) + 8, (xSize * 16) - 1, (ySize * 16) - 1, 12);
						}
					}
				}
			}

			int spaceshipMass = 0;

			for (int i = 0; i < 9; i++)
			{
				spaceshipMass += this.parent.GameData.SpaceshipParts[i].Mass * this.Array_dea2[i];
			}

			if (showSpacheshipDetails && spaceshipMass >= 80)
			{
				if (this.spaceshipBitmaps[5] != null)
				{
					// Instruction address 0x0000:0x052c, size: 5
					this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, 152, 88, this.spaceshipBitmaps[5]!);
				}
			}
		
			if (showSpacheshipDetails)
			{
				// Instruction address 0x0000:0x0559, size: 5
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 240, 8, 80, 192, this.parent.Array_1946_PlayerColours[playerID]);

				// Instruction address 0x0000:0x0571, size: 5
				this.parent.Graphics.F0_VGA_0599_DrawLine(this.parent.Var_aa_Screen0_Rectangle, 0, 8, 0, 199, this.parent.Array_1946_PlayerColours[playerID]);

				// Instruction address 0x0000:0x058a, size: 5
				this.parent.Graphics.F0_VGA_0599_DrawLine(this.parent.Var_aa_Screen0_Rectangle, 0, 199, 240, 199, this.parent.Array_1946_PlayerColours[playerID]);
			}

			int spaceshipSuccess = 100;
			int yPosition = 16;

			// Instruction address 0x0000:0x05ab, size: 5
			this.parent.DrawTools.DrawStringToScreen0("Population:", 242, 16, 0);

			yPosition += 8;

			if (showSpacheshipDetails)
			{
				// Instruction address 0x0000:0x0601, size: 5
				this.parent.DrawTools.DrawStringToScreen0($"{this.Array_dea2[6]}0,000", 242, yPosition, 0);
			}

			yPosition += 8;
			int spaceshipSupport = (100 * this.Array_dea2[7]) / this.parent.CommonTools.CheckValueRange(this.Array_dea2[6], 1, 99);

			if (spaceshipSupport < 100)
			{
				// Instruction address 0x0000:0x0689, size: 5
				this.parent.DrawTools.DrawStringToScreen0($"Support: {spaceshipSupport}%", 242, yPosition, 4);
			}
			else
			{
				// Instruction address 0x0000:0x0689, size: 5
				this.parent.DrawTools.DrawStringToScreen0($"Support: {spaceshipSupport}%", 242, yPosition, 0);
			}

			yPosition += 8;

			if (playerID == this.parent.GameData.HumanPlayerID || this.parent.GameData.GameSettingFlags.EnemyMoves)
			{
				// Instruction address 0x0000:0x06a5, size: 5
				spaceshipSuccess = (this.parent.CommonTools.CheckValueRange(spaceshipSupport, 0, 100) * spaceshipSuccess) / 100;
			}
		
			// Instruction address 0x0000:0x06c9, size: 5
			int spaceshipEnergy = (200 * this.Array_dea2[8]) / this.parent.CommonTools.CheckValueRange(this.Array_dea2[6] + this.Array_dea2[7], 1, 99);

			// Instruction address 0x0000:0x072a, size: 5
			spaceshipSuccess = (this.parent.CommonTools.CheckValueRange(spaceshipEnergy, 0, 100) * spaceshipSuccess) / 100;

			if (showSpacheshipDetails)
			{
				if (spaceshipEnergy < 100)
				{
					// Instruction address 0x0000:0x075c, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"Energy: {spaceshipEnergy}%", 242, yPosition, 4);
				}
				else
				{
					// Instruction address 0x0000:0x075c, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"Energy: {spaceshipEnergy}%", 242, yPosition, 0);
				}
			}

			yPosition += 16;

			if (showSpacheshipDetails)
			{
				// Instruction address 0x0000:0x077c, size: 5
				this.parent.DrawTools.DrawStringToScreen0("Mass:", 242, yPosition, 0);
			}

			yPosition += 8;

			if (showSpacheshipDetails)
			{
				// Instruction address 0x0000:0x080f, size: 5
				this.parent.DrawTools.DrawStringToScreen0($"{spaceshipMass / 10},{spaceshipMass % 10}00 tons", 242, yPosition, 0);
			}

			yPosition += 8;

			// Instruction address 0x0000:0x0827, size: 5
			int spaceshipFuel = (this.Array_dea2[4] * 100) / this.parent.CommonTools.CheckValueRange(this.Array_dea2[3], 1, 99);

			if (showSpacheshipDetails)
			{
				if (spaceshipFuel < 100)
				{
					// Instruction address 0x0000:0x089d, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"Fuel: {spaceshipFuel}%", 242, yPosition, 4);
				}
				else
				{
					// Instruction address 0x0000:0x089d, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"Fuel: {spaceshipFuel}%", 242, yPosition, 0);
				}
			}

			yPosition += 8;

			if (showSpacheshipDetails)
			{
				// Instruction address 0x0000:0x08bd, size: 5
				this.parent.DrawTools.DrawStringToScreen0("Flight Time:", 242, yPosition, 0);
			}

			yPosition += 8;

			// Instruction address 0x0000:0x08dc, size: 5
			int spaceshipTravelTime = (spaceshipMass * 50) / (this.parent.CommonTools.CheckValueRange(10 * this.Array_dea2[3], 0, 10 * this.Array_dea2[4]) + 1);

			if (spaceshipTravelTime > 150)
			{
				spaceshipSuccess -= (spaceshipTravelTime - 150) / 10;
			}

			if (showSpacheshipDetails)
			{
				// Instruction address 0x0000:0x098b, size: 5
				this.parent.DrawTools.DrawStringToScreen0($"{spaceshipTravelTime / 10}.{spaceshipTravelTime % 10} Years", 242, yPosition, 0);
			}

			yPosition += 16;

			// Instruction address 0x0000:0x09a1, size: 5
			spaceshipSuccess = this.parent.CommonTools.CheckValueRange(spaceshipSuccess, 0, 100);

			if (showSpacheshipDetails)
			{
				// (in a font wider than the original's the words would run off the screen)
				string label = (this.parent.DrawTools.GetStringWidth("Prob. of Success") <= 78) ? "Prob. of Success" : "Success:";

				// Instruction address 0x0000:0x09c0, size: 5
				this.parent.DrawTools.DrawStringToScreen0(label, 242, yPosition, 0);
			}

			yPosition += 8;

			if (showSpacheshipDetails)
			{
				// Instruction address 0x0000:0x0a20, size: 5
				this.parent.DrawTools.DrawStringToScreen0($"--- {spaceshipSuccess}% ---", 242, yPosition, 0);
			}

			yPosition += 16;

			if (this.Array_dea2[6] == 0)
			{
				enableLaunch = false;
			}

			if ((this.parent.GameData.SpaceshipFlags & GameData.ShipLaunched(playerID)) != 0)
			{
				if (showSpacheshipDetails)
				{
					// Instruction address 0x0000:0x0a70, size: 5
					this.parent.DrawTools.DrawStringToScreen0(((this.parent.GameData.Players[playerID].SpaceshipETAYear < parent.GameData.Year) ? "Landed!" : "Launched!"),
						242, yPosition, 0);

					yPosition += 16;
				}
			}
			else
			{
				this.parent.GameData.Players[playerID].SpaceshipETAYear = (short)((spaceshipTravelTime / 10) + this.parent.GameData.Year);

				if (playerID == this.parent.GameData.HumanPlayerID && travelAnimationCount < 0 && enableLaunch)
				{
					// Instruction address 0x0000:0x0ab7, size: 5
					this.parent.DrawTools.DrawStringToScreen0("LAUNCH", 256, 190, 0);

					// Instruction address 0x0000:0x0ad2, size: 5
					this.parent.DrawTools.DrawRectangle(242, 188, 76, 9, 0);
				}
			}

			if (showSpacheshipDetails)
			{
				// Instruction address 0x0000:0x0ae0, size: 5
				this.parent.CommonTools.ClearKeyboardAndMouseEvents();
			}

			if (showSpacheshipDetails)
			{
				MouseEvent mouseEvent = this.parent.GetMouseEvent();

				do
				{
					F18_0000_0c49_AnimateSpaceshipTravel();

					if ((this.parent.GameData.SpaceshipFlags & GameData.ShipLaunched(playerID)) != 0)
					{
						// Instruction address 0x0000:0x0b18, size: 5
						this.parent.CommonTools.WaitTimer(2);
					}
					else
					{
						// Instruction address 0x0000:0x0b18, size: 5
						this.parent.CommonTools.WaitTimer(4);
					}

					mouseEvent = this.parent.GetMouseEvent();
				}
				// (as the original: the count is lowered before it is tested, so frames that run out leave 0 and no key is waited
				// for after them; -1 plays until a key or click)
				while (this.parent.kbhit() == 0 && (--travelAnimationCount) != 0 && mouseEvent.Buttons == MouseButtonsEnum.None);

				int navKey = 0;

				if (travelAnimationCount != 0 && mouseEvent.Buttons == MouseButtonsEnum.None)
				{
					// Instruction address 0x0000:0x0b47, size: 5
					navKey = this.parent.CommonTools.GetNavigationKey();
				}

				if (playerID == this.parent.GameData.HumanPlayerID && travelAnimationCount < 0 && enableLaunch)
				{
					if (navKey == 'l' || (mouseEvent.Buttons != MouseButtonsEnum.None && mouseEvent.Position.X > 242 && mouseEvent.Position.Y > 191))
					{
						if ((this.parent.GameData.SpaceshipFlags & GameData.ShipLaunched(this.parent.GameData.HumanPlayerID)) == 0)
						{
							// Instruction address 0x0000:0x0be4, size: 5
							int confirmSelection = this.parent.MenuBoxDialog.ShowDialog(
								$"Confirm spaceship launch.\n({spaceshipSuccess}% chance of success)\n No Launch\n Launch CONFIRMED!\n", 80, 100);

							if (confirmSelection == 1)
							{
								F18_0000_15c3_LaunchSpaceshipDialog(this.parent.GameData.HumanPlayerID);
							}
						}
					}
				}
			}

			this.parent.GameData.Players[playerID].SpaceshipPopulation = (short)this.Array_dea2[6];

			return spaceshipSuccess;
		}

		/// <summary>
		/// Gets data about Space Ship
		/// </summary>
		/// <param name="playerID"></param>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns></returns>
		private int F18_0000_0c11_ValidateSpaceShipData(int playerID, int x, int y)
		{
			//this.oCPU.Log.EnterBlock($"F18_0000_0c11_GetSpaceShipData({playerID}, {xPos}, {yPos})");

			// function body
			if (x >= 0 && x < 15 && y >= 0 && y < 12)
			{
				sbyte sdata = this.parent.GameData.Players[playerID].SpaceshipData[x, y];

				// (as the original: only a structure joins the parts beside it)
				if (sdata == -1 || sdata >= 3)
				{
					return 0;
				}

				return 1;
			}

			return 0;
		}

		/// <summary>
		/// Animates spaceship travel as single pixel
		/// </summary>
		private void F18_0000_0c49_AnimateSpaceshipTravel()
		{
			//this.oCPU.Log.EnterBlock("F18_0000_0c49()");

			// function body
			for (int i = 0; i < 20; i++)
			{
				if (this.Array_6866[i] != 0)
				{
					// Instruction address 0x0000:0x0d22, size: 5
					this.parent.Graphics.F0_VGA_0550_SetPixel(0, this.Array_683e[i], this.Array_6852[i], 0);
				}

				int local_6 = 0;

				switch (i & 0x3)
				{
					case 0:
						this.Array_683e[i] += 2;
						local_6 = 7;
						break;

					case 1:
						this.Array_683e[i]++;
						local_6 = 3;
						break;

					case 2:
					case 3:
						if ((this.Array_687a[0] & 0x1) != 0)
						{
							this.Array_683e[i]++;
						}

						local_6 = 8;
						break;
				}

				if (this.Array_683e[i] > 241)
				{
					this.Array_683e[i] = 1;

					// Instruction address 0x0000:0x0c77, size: 5
					this.Array_6852[i] = this.parent.AnimationRNG.Next(192) + 8;
					this.Array_6866[i] = 0;
				}

				// Instruction address 0x0000:0x0c9c, size: 5
				if (this.parent.Graphics.F0_VGA_038c_GetPixel(0, this.Array_683e[i], this.Array_6852[i]) == 0)
				{
					this.Array_6866[i] = 1;

					// Instruction address 0x0000:0x0cc6, size: 5
					this.parent.Graphics.F0_VGA_0550_SetPixel(0, this.Array_683e[i], this.Array_6852[i], (byte)local_6);
				}
				else
				{
					this.Array_6866[i] = 0;
				}
			}

			this.Array_687a[0]++;
		}

		/// <summary>
		/// Gets spaceship build state
		/// </summary>
		/// <param name="playerID"></param>
		/// <param name="partIndex"></param>
		/// <returns>0 if spaceship is built, 1 if spaceship is partly built, 2 if spaceship is not ready</returns>
		public int F18_0000_0d4f_GetSpaceshipState(int playerID, int partIndex)
		{
			//this.oCPU.Log.EnterBlock($"F18_0000_0d4f({playerID}, {param2})");

			// function body
			this.parent.GameData.AISpaceshipSuccessRate = 0;
			Player player = this.parent.GameData.Players[playerID];
			Player humanPlayer = this.parent.GameData.Players[this.parent.GameData.HumanPlayerID];

			int cellIndex = 0;
			int spaceshipState = 1;
			int selectedCellIndex = 999;

			if (partIndex == 2 || (player.SpaceshipETAYear != -1 && player.SpaceshipETAYear - this.parent.GameData.Year < 15 &&
				(player.SpaceshipETAYear < humanPlayer.SpaceshipETAYear || humanPlayer.SpaceshipETAYear == -1)))
			{
				cellIndex = 33;
			}

			do
			{
				if (this.parent.GameData.Players[playerID].SpaceshipData[this.parent.GameData.SpaceshipCells[cellIndex].X, this.parent.GameData.SpaceshipCells[cellIndex].Y] == -1)
				{
					if (selectedCellIndex == 999)
					{
						if (this.parent.GameData.SpaceshipCells[cellIndex].BitmapIndex >= partIndex * 3 + 3)
						{
							selectedCellIndex = cellIndex;
						}
					}

					if (this.parent.GameData.SpaceshipCells[cellIndex].BitmapIndex / 3 == partIndex)
					{
						spaceshipState = 0;
						break;
					}
				}

				cellIndex++;
			}
			while (cellIndex < this.parent.GameData.SpaceshipCells.Length && (cellIndex - selectedCellIndex < 4 || partIndex == 2 ||
				!this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, this.parent.GameData.Improvements[23 + partIndex].RequiredDiscovery)));

			if (cellIndex >= this.parent.GameData.SpaceshipCells.Length && selectedCellIndex == 999)
			{
				return 2;
			}

			if (spaceshipState != 0 || (cellIndex >= this.parent.GameData.SpaceshipCells.Length && selectedCellIndex != 999))
			{
				return 1;
			}
		
			// Instruction address 0x0000:0x0ec9, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);

			// Instruction address 0x0000:0x0f06, size: 5
			this.parent.DrawTools.DrawCenteredStringToScreen0($"{this.parent.GameData.Players[playerID].Nation} builds space ship.\n", 160, 96, 15);

			// Instruction address 0x0000:0x0f0e, size: 5
			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			F18_0000_0000_LoadAndInitSpaceshipResources();

			// Instruction address 0x0000:0x0f17, size: 5
			this.parent.CommonTools.ClearKeyboardAndMouseEvents();

			this.parent.GameData.Players[playerID].SpaceshipData[this.parent.GameData.SpaceshipCells[cellIndex].X, this.parent.GameData.SpaceshipCells[cellIndex].Y] =
				(sbyte)this.parent.GameData.SpaceshipCells[cellIndex].BitmapIndex;

			this.parent.GameData.AISpaceshipSuccessRate = (short)F18_0000_0259_ShowSpaceshipDialog(playerID, -1, false);
			this.parent.GameData.SpaceshipFlags |= GameData.ShipBuilt(playerID);

			// Instruction address 0x0000:0x0f71, size: 5
			this.parent.CommonTools.ClearKeyboardAndMouseEvents();

			F18_0000_016d_ReleaseSpaceshipResourcesAndRestoreDefaults();

			return 0;
		}

		/// <summary>
		/// Adds spaceship part that the user has built
		/// </summary>
		/// <param name="playerID"></param>
		/// <param name="partType"></param>
		public void F18_0000_0f83_AddSpaceshipPart(int playerID, int partType)
		{
			//this.oCPU.Log.EnterBlock($"F18_0000_0f83({playerID}, {param2})");

			// function body
			// Instruction address 0x0000:0x0f9d, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);

			F18_0000_0000_LoadAndInitSpaceshipResources();

			F18_0000_0259_ShowSpaceshipDialog(playerID, 15, false);

			// Instruction address 0x0000:0x0fbb, size: 5
			this.parent.CommonTools.ClearKeyboardAndMouseEvents();

			int cellIndex = -1;
			int partSelection = 0;

			switch (partType)
			{
				case 0:
					int cell1Low = 99;
					int cell1High = -1;

					for (int j = 0; j < 33; j++)
					{
						if (this.parent.GameData.Players[playerID].SpaceshipData[this.parent.GameData.SpaceshipCells[j].X, this.parent.GameData.SpaceshipCells[j].Y] == -1)
						{
							if (this.parent.GameData.SpaceshipCells[j].BitmapIndex < 3 && cell1Low == 99)
							{
								cell1Low = j;
							}
						}
						else if (this.parent.GameData.SpaceshipCells[j].BitmapIndex >= 3)
						{
							cell1High = j;
						}
					}

					int cell2Low = 99;
					int cell2High = -1;

					for (int j = 33; j < this.parent.GameData.SpaceshipCells.Length; j++)
					{
						if (this.parent.GameData.Players[playerID].SpaceshipData[this.parent.GameData.SpaceshipCells[j].X, this.parent.GameData.SpaceshipCells[j].Y] == -1)
						{
							if (this.parent.GameData.SpaceshipCells[j].BitmapIndex < 3 && cell2Low == 99)
							{
								cell2Low = j;
							}
						}
						else
						{
							if (this.parent.GameData.SpaceshipCells[j].BitmapIndex >= 3)
							{
								cell2High = j;
							}
						}
					}

					if (cell2High - cell2Low < cell1High - cell1Low)
					{
						cellIndex = cell1Low;
					}
					else
					{
						cellIndex = cell2Low;
					}

					if (cellIndex >= this.parent.GameData.SpaceshipCells.Length)
					{
						cellIndex = -1;

						this.parent.MenuBoxDialog.ShowDialog($"No further {this.parent.GameData.Improvements[22 + partType].Name} required.\n", 100, 80);

						this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].SpaceshipSuccessRate = (short)F18_0000_0259_ShowSpaceshipDialog(playerID, -1, true);

						F18_0000_016d_ReleaseSpaceshipResourcesAndRestoreDefaults();
						return;
					}
					break;

				case 1:
					if (this.Array_687a[1] == 3)
					{
						this.parent.MenuBoxDialog.ShowDialog($"No further {this.parent.GameData.Improvements[22 + partType].Name} required.\n", 100, 80);

						this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].SpaceshipSuccessRate = (short)F18_0000_0259_ShowSpaceshipDialog(playerID, -1, true);

						F18_0000_016d_ReleaseSpaceshipResourcesAndRestoreDefaults();
						return;
					}
					else
					{
						while (true)
						{
							this.parent.Var_b276_MenuBoxDisabledOptions = this.Array_687a[1];

							// Instruction address 0x0000:0x0fea, size: 5
							partSelection = this.parent.MenuBoxDialog.ShowDialog("Type?\n Propulsion\n Fuel\n", 100, 80) + 3;

							if (partSelection < 3)
							{
								F18_0000_016d_ReleaseSpaceshipResourcesAndRestoreDefaults();
								return;
							}

							if ((this.Array_687a[partType] & (0x1 << (partSelection - 3))) == 0)
							{
								for (cellIndex = 0; cellIndex < this.parent.GameData.SpaceshipCells.Length; cellIndex++)
								{
									if (this.parent.GameData.Players[playerID].SpaceshipData[this.parent.GameData.SpaceshipCells[cellIndex].X, this.parent.GameData.SpaceshipCells[cellIndex].Y] == -1)
									{
										if (this.parent.GameData.SpaceshipCells[cellIndex].BitmapIndex == partSelection)
											break;
									}
								}

								if (cellIndex >= this.parent.GameData.SpaceshipCells.Length)
								{
									cellIndex = -1;
									this.Array_687a[partType] |= 0x1 << (partSelection - 3);
								}
							}

							if (this.Array_687a[1] != 3 && (this.Array_687a[partType] & (0x1 << (partSelection - 3))) != 0)
							{
								this.parent.MenuBoxDialog.ShowDialog($"No further {this.parent.GameData.SpaceshipParts[partSelection].Name} required.\n", 100, 80);

								F18_0000_0259_ShowSpaceshipDialog(playerID, 15, false);
							}
							else
							{
								break;
							}
						}
					}
					break;

				case 2:
					if (this.Array_687a[2] == 7)
					{
						this.parent.MenuBoxDialog.ShowDialog($"No further {this.parent.GameData.Improvements[22 + partType].Name} required.\n", 100, 80);

						this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].SpaceshipSuccessRate = (short)F18_0000_0259_ShowSpaceshipDialog(playerID, -1, true);

						F18_0000_016d_ReleaseSpaceshipResourcesAndRestoreDefaults();
					}
					else
					{
						while (true)
						{
							this.parent.Var_b276_MenuBoxDisabledOptions = this.Array_687a[2];

							// Instruction address 0x0000:0x1020, size: 5
							partSelection = this.parent.MenuBoxDialog.ShowDialog("Type?\n Habitation\n Life Support\n Solar Panel\n", 100, 80) + 6;

							if (partSelection < 6)
							{
								F18_0000_016d_ReleaseSpaceshipResourcesAndRestoreDefaults();
								return;
							}

							if ((this.Array_687a[partType] & (0x1 << (partSelection - 6))) == 0)
							{
								for (cellIndex = 0; cellIndex < this.parent.GameData.SpaceshipCells.Length; cellIndex++)
								{
									if (this.parent.GameData.Players[playerID].SpaceshipData[this.parent.GameData.SpaceshipCells[cellIndex].X, this.parent.GameData.SpaceshipCells[cellIndex].Y] == -1)
									{
										if (this.parent.GameData.SpaceshipCells[cellIndex].BitmapIndex == partSelection)
											break;
									}
								}

								if (cellIndex >= this.parent.GameData.SpaceshipCells.Length)
								{
									cellIndex = -1;
									this.Array_687a[partType] |= 0x1 << (partSelection - 6);
								}
							}

							if (this.Array_687a[2] != 7 && (this.Array_687a[partType] & (0x1 << (partSelection - 6))) != 0)
							{
								this.parent.MenuBoxDialog.ShowDialog($"No further {this.parent.GameData.SpaceshipParts[partSelection].Name} required.\n", 100, 80);

								F18_0000_0259_ShowSpaceshipDialog(playerID, 15, false);
							}
							else
							{
								break;
							}
						}
					}
					break;
			}

			if (cellIndex != -1)
			{
				this.parent.GameData.Players[playerID].SpaceshipData[this.parent.GameData.SpaceshipCells[cellIndex].X,
					this.parent.GameData.SpaceshipCells[cellIndex].Y] = (sbyte)this.parent.GameData.SpaceshipCells[cellIndex].BitmapIndex;

				//Debug.WriteLine($"Cell: [{this.parent.GameData.SpaceshipCells[cellIndex].X}, {this.parent.GameData.SpaceshipCells[cellIndex].Y}] = " +
				//	$"{this.parent.GameData.SpaceshipCells[cellIndex].BitmapIndex}");

				if ((this.parent.GameData.SpaceshipFlags & GameData.ShipBuilt(playerID)) == 0)
				{
					for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
					{
						if ((this.parent.GameData.SpaceshipFlags & GameData.ShipBuilt(i)) != 0)
						{
							this.parent.GameData.Players[i].ContactPlayerCount = 0;
						}
					}

					this.parent.GameData.SpaceshipFlags |= GameData.ShipBuilt(playerID);
				}

				this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].SpaceshipSuccessRate = (short)F18_0000_0259_ShowSpaceshipDialog(playerID, -1, true);

				F18_0000_016d_ReleaseSpaceshipResourcesAndRestoreDefaults();
				return;
			}

			F18_0000_016d_ReleaseSpaceshipResourcesAndRestoreDefaults();
		}

		/// <summary>
		/// Shows spaceship nation selection dialog
		/// </summary>
		public void F18_0000_1527_ShowSpaceshipNationDialog()
		{
			// this.oCPU.Log.EnterBlock("F18_0000_1527_ShowSpaceshipNationDialog()");

			// function body
			if ((this.parent.GameData.SpaceshipFlags & GameData.AnyShipBuilt) != 0)
			{
				// Instruction address 0x0000:0x1540, size: 5
				StringBuilder nationList = new();

				nationList.Append("Which nation?\n ");

				for (int local_4 = 1; local_4 < this.parent.GameData.PlayerCount; local_4++)
				{
					// Instruction address 0x0000:0x155a, size: 5
					nationList.Append($"{this.parent.GameData.Players[local_4].Nationality}\n ");
				}

				this.parent.Var_b276_MenuBoxDisabledOptions = 0;

				for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
				{
					if ((this.parent.GameData.SpaceshipFlags & GameData.ShipBuilt(i)) == 0)
						this.parent.Var_b276_MenuBoxDisabledOptions |= 0x1 << (i - 1);
				}

				// Instruction address 0x0000:0x1593, size: 5
				int selectedNation = this.parent.MenuBoxDialog.ShowDialog(nationList.ToString(), 100, 80) + 1;

				if (selectedNation > 0)
				{
					F18_0000_0000_LoadAndInitSpaceshipResources();

					F18_0000_0259_ShowSpaceshipDialog(selectedNation, -1, true);

					F18_0000_016d_ReleaseSpaceshipResourcesAndRestoreDefaults();
				}
			}
		}

		/// <summary>
		/// Launch spaceship dialog
		/// </summary>
		/// <param name="playerID"></param>
		public void F18_0000_15c3_LaunchSpaceshipDialog(int playerID)
		{
			//this.oCPU.Log.EnterBlock($"F18_0000_15c3({playerID})");

			// function body
			this.parent.GameData.SpaceshipFlags |= GameData.ShipLaunched(playerID);

			// Instruction address 0x0000:0x15eb, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);

			// Instruction address 0x0000:0x15f3, size: 5
			this.parent.CommonTools.ClearKeyboardAndMouseEvents();

			// Instruction address 0x0000:0x162d, size: 5
			this.parent.DrawTools.DrawCenteredStringToScreen0($"{this.parent.GameData.Players[playerID].Nation} launched space ship!", 160, 92, 15);

			// Instruction address 0x0000:0x1686, size: 5
			this.parent.DrawTools.DrawCenteredStringToScreen0($"Estimated arrival in {this.parent.GameData.Players[playerID].SpaceshipETAYear}.\n", 160, 100, 15);

			this.parent.GameData.Players[playerID].SpaceshipLaunchYear = parent.GameData.Year;

			if (playerID != this.parent.GameData.HumanPlayerID)
			{
				F18_0000_0000_LoadAndInitSpaceshipResources();
			}
		
			// Instruction address 0x0000:0x16a1, size: 5
			this.parent.CommonTools.ClearKeyboardAndMouseEvents();

			// Instruction address 0x0000:0x16a6, size: 5
			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			F18_0000_0259_ShowSpaceshipDialog(playerID, -1, false);

			if (playerID != this.parent.GameData.HumanPlayerID)
			{
				F18_0000_016d_ReleaseSpaceshipResourcesAndRestoreDefaults();
			}
		}
	}
}
