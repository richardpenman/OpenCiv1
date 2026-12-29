using OpenCiv1.UI;
using System.Text;

namespace OpenCiv1
{
	public class Reports
	{
		private OpenCiv1Game parent;

		public Reports(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		/// <summary>
		/// Shows World Map report
		/// </summary>
		public void F12_0000_0000_ShowWorldMapReport()
		{
			//this.oCPU.Log.EnterBlock($"F12_0000_0000_ShowWorldMapPopup({flag})");

			// function body
			// Instruction address 0x0000:0x0025, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			// Instruction address 0x0000:0x0040, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);

			int playerID = this.parent.GameData.HumanPlayerID;
			int xOffset = 40 - this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].XStart;
			int yMedian;
			int yMinimum = int.MaxValue;
			int playerMask = 0x1 << this.parent.GameData.HumanPlayerID;
			int yMaximum = 0;

			if (this.parent.GlobalPreferences.Debug.DebugMode)
			{
				yMedian = 0;
				xOffset = 0;
			}
			else
			{
				for (int i = 0; i < 128; i++)
				{
					if (this.parent.GameData.Players[playerID].Units[i].UnitType != UnitTypeEnum.None)
					{
						if (yMinimum > this.parent.GameData.Players[playerID].Units[i].Position.Y)
						{
							yMinimum = this.parent.GameData.Players[playerID].Units[i].Position.Y;
						}

						if (yMaximum < this.parent.GameData.Players[playerID].Units[i].Position.Y)
						{
							yMaximum = this.parent.GameData.Players[playerID].Units[i].Position.Y;
						}
					}
				}

				for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
				{
					if (this.parent.GameData.Cities[i].PlayerID == this.parent.GameData.HumanPlayerID)
					{
						if (yMinimum > this.parent.GameData.Cities[i].Position.Y)
						{
							yMinimum = this.parent.GameData.Cities[i].Position.Y;
						}

						if (yMaximum < this.parent.GameData.Cities[i].Position.Y)
						{
							yMaximum = this.parent.GameData.Cities[i].Position.Y;
						}
					}
				}

				for (int i = 0; i < 80; i++)
				{
					if ((this.parent.GameData.MapVisibility[i, 0] & playerMask) != 0 || (this.parent.GameData.MapVisibility[i, 1] & playerMask) != 0)
					{
						yMinimum = 0;
						yMaximum = 49;
					}
				}

				yMedian = 25 - ((yMaximum + yMinimum) / 2);
			}

			for (int i = 0; i < 50; i++)
			{
				for (int j = 0; j < 80; j++)
				{
					if (this.parent.GlobalPreferences.Debug.DebugMode || 
						(this.parent.MapManagement.ValidateMapCoordinates(0, i + yMedian) && (this.parent.GameData.MapVisibility[j, i] & playerMask) != 0))
					{
						int cellX = this.parent.MapManagement.AdjustXPosition(j + xOffset) * 4;
						int cellY = (i + yMedian) * 4;
						TerrainTypeEnum terrainType = this.parent.MapManagement.GetTerrainType(j, i);

						// Instruction address 0x0000:0x0359, size: 5
						this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19e8_Screen2_Rectangle,
							160 + ((int)terrainType * 4), 111 + (((j + i) & 1) * 4), 4, 4,
							this.parent.Var_aa_Screen0_Rectangle, cellX, cellY);

						// Instruction address 0x0000:0x01ae, size: 5
						if (this.parent.MapManagement.F0_2aea_1585_GetVisibleTerrainImprovements(j, i).HasFlag(TerrainImprovementFlagsEnum.City))
						{
							// Instruction address 0x0000:0x01c0, size: 5
							int cityID = this.parent.MapManagement.GetCityByLocation(j, i);

							if (this.parent.GlobalPreferences.Debug.DebugMode ||
								this.parent.GameData.Cities[cityID].VisibleSize != 0 || 
								this.parent.GameData.Cities[cityID].PlayerID == this.parent.GameData.HumanPlayerID)
							{
								// Instruction address 0x0000:0x01f5, size: 5
								int cityPlayerID = this.parent.MapManagement.F0_2aea_1369_GetCityOwner(j, i);

								// Instruction address 0x0000:0x02a2, size: 5
								this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle,
									cellX, cellY, 4, 4, this.parent.PlayerMapColours[cityPlayerID]);
							}
						}
						else
						{
							// Instruction address 0x0000:0x0215, size: 5
							int unitPlayerID = this.parent.MapManagement.F0_2aea_14e0_GetCellActiveUnitPlayerID(j, i);

							if (unitPlayerID != -1)
							{
								// Instruction address 0x0000:0x023d, size: 5
								int unitID = this.parent.MapManagement.F0_2aea_1458_GetCellActiveUnitID(j, i);

								if (this.parent.GlobalPreferences.Debug.DebugMode || 
									unitPlayerID == this.parent.GameData.HumanPlayerID ||
									(this.parent.GameData.Players[unitPlayerID].Units[unitID].VisibleByPlayer & (0x1 << this.parent.GameData.HumanPlayerID)) != 0)
								{
									// Instruction address 0x0000:0x0288, size: 5
									this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, cellX + 1, cellY + 1, 3, 3, 0);

									// Instruction address 0x0000:0x02a2, size: 5
									this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, cellX, cellY, 3, 3, 
										this.parent.PlayerMapColours[unitPlayerID]);
								}
							}
						}
					}
				}
			}

			// Instruction address 0x0000:0x037c, size: 5
			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			// Instruction address 0x0000:0x0399, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}

		/// <summary>
		/// Shows Continent statistics report
		/// </summary>
		public void F12_0000_03ac_ShowContinentStatisticReport()
		{
			//this.oCPU.Log.EnterBlock("F12_0000_03ac()");

			// function body
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			// (seven civilizations fill the screen: a big game has two pages)
			for (int first = 1; first < this.parent.GameData.PlayerCount; first += 7)
			{
				// Instruction address 0x0000:0x03d2, size: 5
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 4);

				for (int i = first; i < first + 7; i++)
				{
					// Instruction address 0x0000:0x03f9, size: 5
					this.parent.DrawTools.DrawStringWithShadowToScreen0(
						this.parent.GameData.Players[i].Nationality, (i - first + 1) * 40, 8, this.parent.PlayerTextColours[i]);

					// Instruction address 0x0000:0x0411, size: 5
					this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, (i - first + 1) * 40, 16, this.parent.Array_d4ce[64 + (i * 32)]);
				}

				for (int i = 1; i < 15; i++)
				{
					int y = 24 + i * 8;

					// Instruction address 0x0000:0x054e, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"{this.parent.GameData.Continents[i].Size}", 8, y, 0);

					for (int j = first; j < first + 7; j++)
					{
						if (this.parent.GameData.Players[j].Continents[i].Attack != 0)
						{
							// Instruction address 0x0000:0x04f4, size: 5
							this.parent.DrawTools.DrawStringToScreen0(
								$"{this.parent.GameData.Players[j].Continents[i].Defense}/{this.parent.GameData.Players[j].Continents[i].Attack}/" +
									$"{this.parent.GameData.Players[j].Continents[i].CityCount}",
								(j - first + 1) * 40, y, this.parent.PlayerTextColours[j]);
						}
					}
				}

				// Instruction address 0x0000:0x055e, size: 5
				this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();
			}

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}

		/// <summary>
		/// Shows Power/Score Graph report
		/// </summary>
		public void F12_0000_0573_ShowPowerGraphReport()
		{
			//this.oCPU.Log.EnterBlock("F12_0000_0573()");

			// function body
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			// Instruction address 0x0000:0x0599, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 8);

			// Instruction address 0x0000:0x05b9, size: 5
			this.parent.DrawTools.DrawRectangle(4, 9, 311, 183, 0);

			this.parent.Var_aa_Screen0_Rectangle.FontID = 2;

			for (int i = 0; i <= this.parent.GameData.TurnCount && i <= 600; i += 50)
			{
				// Instruction address 0x0000:0x05ee, size: 5
				this.parent.Graphics.F0_VGA_0599_DrawLine(this.parent.Var_aa_Screen0_Rectangle, i / 2 + 4, 9, i / 2 + 4, 192, 0);

				// a year every 100 turns (as the original; every 100 turns, not only below 100, which put 4000BC and
				// 3000BC over each other)
				if ((i % 100) == 0)
				{
					// Instruction address 0x0000:0x0667, size: 5 (the year with no space, as in the original: 4000BC)
					this.parent.DrawTools.DrawStringToScreen0(
						this.parent.GameEngine.YearToString(this.parent.GameEngine.TurnCountToYear(i)).Replace(" ", "", StringComparison.Ordinal), i / 2, 194, 15);
				}
			}

			this.parent.Var_aa_Screen0_Rectangle.FontID = 1;

			int maximumScoreValue = 50;

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				if ((this.parent.GameData.ActiveCivilizations & (0x1 << i)) != 0 || i <= this.parent.GameData.AIOpponentCount + 1)
				{
					// Instruction address 0x0000:0x070b, size: 5
					this.parent.DrawTools.DrawStringToScreen0(
						this.parent.GameData.Players[i].Nationality, 8, (i * 8) + 4, this.parent.PlayerTextColours[i]);

					// The graph keeps one value every 4 turns for at most 150 values, as drawn below
					for (int j = 0; this.parent.GameData.TurnCount / 4 > j && j < 150; j++)
					{
						if (maximumScoreValue < this.parent.GameData.ScoreGraphData[j * this.parent.GameData.PlayerCount + i])
						{
							maximumScoreValue = this.parent.GameData.ScoreGraphData[j * this.parent.GameData.PlayerCount + i];
						}
					}
				}
			}

			// Instruction address 0x0000:0x072b, size: 5
			this.parent.DrawTools.DrawStringWithShadowToScreen0("CIVILIZATION POWERGraph", 100, 2, 15);

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				if ((this.parent.GameData.ActiveCivilizations & (0x1 << i)) != 0 || i <= this.parent.GameData.AIOpponentCount + 1)
				{
					int startX = 0;
					int startY = 0;

					for (int j = 0; this.parent.GameData.TurnCount / 4 > j; j++)
					{
						if (j < 150)
						{
							int endX = j * 2;
							int endY = (180 * this.parent.GameData.ScoreGraphData[j * this.parent.GameData.PlayerCount + i]) / maximumScoreValue;

							// Instruction address 0x0000:0x0785, size: 5
							this.parent.Graphics.F0_VGA_0599_DrawLine(this.parent.Var_aa_Screen0_Rectangle,
								startX + 4, 192 - startY, endX + 4, 192 - endY, this.parent.PlayerTextColours[i]);

							startX = endX;
							startY = endY;
						}
					}
				}
			}

			// Instruction address 0x0000:0x07ea, size: 5
			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}

		/// <summary>
		/// Shows Wonders of the World report
		/// </summary>
		public void F12_0000_080d_ShowWondersOfTheWorldReport()
		{
			//this.oCPU.Log.EnterBlock("F12_0000_080d_ShowWondersOfTheWorldPopup()");

			// function body
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			int y = 999;

			for(int i = 1; i < 22; i++)
			{
				if (this.parent.GameData.WonderCityID[i] != -1)
				{
					if (y > 180)
					{
						if (y != 999)
						{
							// Instruction address 0x0000:0x0925, size: 5
							this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();
						}

						// Instruction address 0x0000:0x093e, size: 5
						this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 3);

						// Instruction address 0x0000:0x0956, size: 5
						this.parent.DrawTools.DrawStringWithShadowToScreen0("The Wonders of the World", 100, 12, 15);

						y = 32;
					}

					int wonderCityID = this.parent.GameData.WonderCityID[i];
					int wonderPlayerID = (wonderCityID < 0 || wonderCityID >= this.parent.GameData.Cities.Length) ? -1 : this.parent.GameData.Cities[wonderCityID].PlayerID;
					string wonderText;

					if (this.parent.GameData.WonderCityID[i] != this.parent.GameData.Cities.Length)
					{
						/*if (i < 8)
						{
							wonderText = $"The {this.oParent.GameData.Wonders[i].Name} of {this.oParent.Segment_2459.F0_2459_08c6_GetCityName(wonderCityID)}. "+
								$"({this.oParent.GameData.Players[wonderPlayerID].Nationality})";
						}
						else
						{*/
							wonderText = $"{this.parent.GameData.Wonders[i].Name} in {this.parent.Actions.F0_2459_08c6_GetCityName(wonderCityID)}. "+
								$"({this.parent.GameData.Players[wonderPlayerID].Nationality})";
						//}
					}
					else
					{
						wonderText = $"{((i < 8) ? "The " : "")}{this.parent.GameData.Wonders[i].Name} (Destroyed)";

						wonderPlayerID = 0;
					}

					// Instruction address 0x0000:0x08a9, size: 5
					this.parent.DrawTools.DrawRectangle(8, y, 303, 15, this.parent.PlayerTextColours[wonderPlayerID]);

					// Instruction address 0x0000:0x08c8, size: 5
					this.parent.CityWorker.F0_1d12_7045_DrawWonderOrImprovement(i + 24, 16, y + 3);

					// Instruction address 0x0000:0x08f3, size: 5
					this.parent.DrawTools.DrawStringToScreen0(this.parent.LanguageTools.F0_2f4d_04f7_TrimStringToWidth(wonderText, 270), 40, y + 5, 15);

					y += 24;
				}
			}

			// Instruction address 0x0000:0x09cf, size: 5
			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}

		private string[] historicalNames = { "Herodotus", "Pliny", "Toynbee", "Gibbon" };
		private string[] reportTypes = { "Wealthiest", "Most Powerful", "Most Advanced", "Happiest", "Largest" };
		private string[] reportGrades = { "Glorious", "Great", "Fine", "Mediocre", "Puny", "Pathetic", "Hopeless" };

		/// <summary>
		/// Creates player history ranking report of random type
		/// </summary>
		public void F12_0000_09e2_PlayerHistoryRankingReport()
		{
			if (this.parent.BotsOnly)
				return;

			//this.oCPU.Log.EnterBlock("F12_0000_09e2()");

			// function body
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			// Instruction address 0x0000:0x0a17, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 3);

			// Instruction address 0x0000:0x09f8, size: 5
			int reportType = this.parent.GameRNG.Next(5);

			// Instruction address 0x0000:0x0a5f, size: 5
			this.parent.DrawTools.DrawCenteredStringToScreen0($"{historicalNames[this.parent.GameRNG.Next(4)]} completes his epic history on", 160, 4, 15);

			// Instruction address 0x0000:0x0aac, size: 5
			this.parent.DrawTools.DrawCenteredStringToScreen0($"'The {reportTypes[reportType]} Leaders in the World'.", 160, 12, 15);

			int[] playerGrades = new int[this.parent.GameData.PlayerCount];

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				playerGrades[i] = 0;
			}

			for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
			{
				if (this.parent.GameData.Cities[i].PlayerID != -1 && this.parent.GameData.Cities[i].Status != CityStatusEnum.Invalid)
				{
					// Instruction address 0x0000:0x0aee, size: 5
					this.parent.CityWorker.F0_1d12_0045_ProcessCityState(i, -1);

					if (reportType == 3)
					{
						playerGrades[this.parent.GameData.Cities[i].PlayerID] += this.parent.GameData.Cities[i].ActualSize + this.parent.Var_70e2_CityHappyCitizenCount - this.parent.Var_70e4_CityUnhappyCitizenCount;
					}

					if (reportType == 4)
					{
						playerGrades[this.parent.GameData.Cities[i].PlayerID] += this.parent.GameData.Cities[i].ActualSize;
					}
				}
			}

			for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
			{
				switch (reportType)
				{
					case 0:
						playerGrades[i] = this.parent.GameData.Players[i].Coins;
						break;

					case 1:
						playerGrades[i] = this.parent.GameData.Players[i].MilitaryPower;
						break;

					case 2:
						playerGrades[i] = 0;

						for (int j = 0; j < 72; j++)
						{
							if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(i, (TechnologyAdvanceEnum)j))
							{
								playerGrades[i]++;
							}
						}
						break;
				}
			}

			int y = 32;
			int rank = 0;

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				if ((this.parent.GameData.ActiveCivilizations & (0x1 << i)) != 0)
				{
					int maximumGrade = 0;
					int selectedPlayerID = -1;

					for (int j = 1; j < this.parent.GameData.PlayerCount; j++)
					{
						if (playerGrades[j] >= maximumGrade)
						{
							if ((this.parent.GameData.ActiveCivilizations & (0x1 << j)) != 0)
							{
								maximumGrade = playerGrades[j];
								selectedPlayerID = j;
							}
						}
					}

					if (selectedPlayerID != -1)
					{
						// (only the first seven are named)
						if (rank < reportGrades.Length && (this.parent.GlobalPreferences.Debug.DebugMode || this.parent.GameData.DifficultyLevel == 0 || selectedPlayerID == this.parent.GameData.HumanPlayerID ||
							this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Diplomacy[selectedPlayerID].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished)))
						{
							// Instruction address 0x0000:0x0ca5, size: 5
							this.parent.CommonTools.WaitTimer(60);

							// Instruction address 0x0000:0x0ccd, size: 5
							this.parent.GameEngine.F0_1238_14a3_DrawMiniPalace(selectedPlayerID,
								this.parent.GameEngine.F0_1238_1c98_GetPalaceLevelFromScore(this.parent.GameData.Players[selectedPlayerID].Score),
								128, y - 13);

							// Instruction address 0x0000:0x0ce8, size: 5
							this.parent.DrawTools.DrawRectangle(8, y, 303, 15, this.parent.PlayerTextColours[selectedPlayerID]);

							// Instruction address 0x0000:0x0d03, size: 5
							this.parent.DrawTools.DrawStringToScreen0(
								$"{(rank + 1)}. The {reportGrades[rank]} {this.parent.GameData.Players[selectedPlayerID].Name} " +
									$"of the {this.parent.GameData.Players[selectedPlayerID].Nation}.", 40, y + 5, 15);

							y += 24;
						}

						this.parent.GameData.Players[selectedPlayerID].HistoryRankingScore += (short)Math.Max(7 - rank, 0);

						rank++;

						playerGrades[selectedPlayerID] = -1;
					}
				}
			}

			this.parent.GameData.Players[0].HistoryRankingScore++;

			// Instruction address 0x0000:0x0d53, size: 5
			this.parent.CommonTools.ClearKeyboardAndMouseEvents();

			// Instruction address 0x0000:0x0d58, size: 5
			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}

		/// <summary>
		/// Shows Demographics report
		/// </summary>
		/// <param name="playerID"></param>
		public void F12_0000_0d6d_ShowsDemographicsReport(short playerID)
		{
			//this.oCPU.Log.EnterBlock($"F12_0000_0d6d_ShowsDemographicsPopup({playerID})");

			// function body
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			// Instruction address 0x0000:0x0d94, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 1);

			// Instruction address 0x0000:0x0dd1, size: 5
			this.parent.DrawTools.DrawCenteredStringToScreen0($"{this.parent.GameData.Players[playerID].Nationality} Demographics", 160, 4, 15);

			int[] cityGrowthCounts = new int[this.parent.GameData.PlayerCount];
			int[] happyValues = new int[this.parent.GameData.PlayerCount];
			int[] productivityValues = new int[this.parent.GameData.PlayerCount];
			int[] populationGrowthValues = new int[this.parent.GameData.PlayerCount];
			int[] educationCounts = new int[this.parent.GameData.PlayerCount];
			int[] productionValues = new int[this.parent.GameData.PlayerCount];
			int[] incomeValues = new int[this.parent.GameData.PlayerCount];
			int[] pollutionValues = new int[this.parent.GameData.PlayerCount];
			int[] citySizes = new int[this.parent.GameData.PlayerCount];
			int[] cityCounts = new int[this.parent.GameData.PlayerCount];

			int[] rankData = new int[this.parent.GameData.PlayerCount];

			for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
			{
				citySizes[i] = 1;
				populationGrowthValues[i] = 0;
				cityCounts[i] = 0;
				incomeValues[i] = 0;
				educationCounts[i] = 0;
				cityGrowthCounts[i] = 0;
				pollutionValues[i] = 0;
				happyValues[i] = 0;
				productivityValues[i] = 0;
				productionValues[i] = 0;
			}

			for (int i = 0; i < 80; i++)
			{
				for (int j = 2; j < 48; j++)
				{
					if (this.parent.MapManagement.GetTerrainType(i, j) != TerrainTypeEnum.Water)
					{
						int cityPlayerID = this.parent.MapManagement.F0_2aea_1369_GetCityOwner(i, j);

						if (cityPlayerID != -1)
						{
							cityCounts[cityPlayerID]++;
						}
					}
				}
			}

			for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
			{
				City city = this.parent.GameData.Cities[i];

				if (city.PlayerID != -1 && city.Status != CityStatusEnum.Invalid)
				{
					// !!! Variables Var_6c98, Var_b882, Var_70e2, Var_70e4 and Var_70da_Arr
					// are processed by F0_1d12_0045_ProcessCityState, but we still don't know it's meaning
					this.parent.CityWorker.F0_1d12_0045_ProcessCityState(i, -1);

					int cityPlayerID = city.PlayerID;
					int actualCitySize = city.ActualSize;

					citySizes[cityPlayerID] += actualCitySize;
					happyValues[cityPlayerID] += actualCitySize + this.parent.Var_70e2_CityHappyCitizenCount - this.parent.Var_70e4_CityUnhappyCitizenCount;
					incomeValues[cityPlayerID] += (this.parent.Var_70da_Arr[3] * 2) + this.parent.Var_e17a;
					populationGrowthValues[cityPlayerID] += this.parent.Var_70da_Arr[0] - (actualCitySize * 2);
					productivityValues[cityPlayerID] += this.parent.Var_70da_Arr[0] + this.parent.Var_70da_Arr[1] + this.parent.Var_70da_Arr[2];
					productionValues[cityPlayerID] += this.parent.Var_70da_Arr[1];

					int local_68 = (this.parent.Var_70da_Arr[1] / this.parent.Var_6c98) - 20 + (actualCitySize * this.parent.Var_b882) / 4;

					if (local_68 > 0)
					{
						pollutionValues[cityPlayerID] += local_68;
					}

					if (this.parent.GameData.Cities[i].HasImprovement(ImprovementEnum.Granary))
					{
						cityGrowthCounts[cityPlayerID] += actualCitySize;
					}
				
					if (this.parent.GameData.Cities[i].HasImprovement(ImprovementEnum.Aqueduct))
					{						
						cityGrowthCounts[cityPlayerID] += actualCitySize;
					}
				
					if (this.parent.GameData.Cities[i].HasImprovement(ImprovementEnum.Library))
					{						
						educationCounts[cityPlayerID] += actualCitySize;
					}
				
					if (this.parent.GameData.Cities[i].HasImprovement(ImprovementEnum.University))
					{						
						educationCounts[cityPlayerID] += actualCitySize;
					}
				}
			}

			int yPosition = 24;

			// Instruction address 0x0000:0x0fbb, size: 5
			this.parent.DrawTools.DrawStringWithShadowToScreen0("Approval Rating:", 8, 24, 15);

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				rankData[i] = (50 * happyValues[i]) / citySizes[i];

				if (i == playerID)
				{
					// Instruction address 0x0000:0x102d, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"{rankData[i]}%", 104, yPosition, 15);
				}
			}

			PrintPlayerRank(rankData, yPosition, "%");

			yPosition += 12;

			// Instruction address 0x0000:0x1064, size: 5
			this.parent.DrawTools.DrawStringWithShadowToScreen0("Population:", 8, yPosition, 15);

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				int populationCount = this.parent.GameEngine.GetPlayerPopulationCount(i);

				rankData[i] = populationCount;

				if (i == playerID)
				{
					// Instruction address 0x0000:0x10a1, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"{this.parent.GameEngine.PopulationValueToString(populationCount)}", 104, yPosition, 15);
				}
			}

			PrintPlayerRank(rankData, yPosition, "0000");

			yPosition += 12;

			// !!! What does GNP mean, find the correct explanation and be descriptive
			// Instruction address 0x0000:0x10d8, size: 5
			this.parent.DrawTools.DrawStringWithShadowToScreen0("GNP:", 8, yPosition, 15);

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				rankData[i] = incomeValues[i];

				if (i == playerID)
				{
					// Instruction address 0x0000:0x1145, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"{rankData[i]} million $", 104, yPosition, 15);
				}
			}

			PrintPlayerRank(rankData, yPosition, "M$");

			yPosition += 12;

			// Instruction address 0x0000:0x117c, size: 5
			this.parent.DrawTools.DrawStringWithShadowToScreen0("Mfg. Goods:", 8, yPosition, 15);

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				rankData[i] = productionValues[i];

				if (i == playerID)
				{
					// Instruction address 0x0000:0x11e4, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"{rankData[i]} Mtons", 104, yPosition, 15);
				}
			}

			PrintPlayerRank(rankData, yPosition, " Mtons");

			yPosition += 12;

			// Instruction address 0x0000:0x121b, size: 5
			this.parent.DrawTools.DrawStringWithShadowToScreen0("Land Area:", 8, yPosition, 15);

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				rankData[i] = cityCounts[i];

				if (i == playerID)
				{
					// Instruction address 0x0000:0x1289, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"{rankData[i]},000 sq.miles", 104, yPosition, 15);
				}
			}

			PrintPlayerRank(rankData, yPosition, ",000");

			yPosition += 12;

			// Instruction address 0x0000:0x12c0, size: 5
			this.parent.DrawTools.DrawStringWithShadowToScreen0("Literacy:", 8, yPosition, 15);

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				rankData[i] = ((citySizes[i] * 2 + educationCounts[i]) * 2) / citySizes[i];

				if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(i, TechnologyAdvanceEnum.Alphabet))
				{
					rankData[i] *= 2;
				}

				if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(i, TechnologyAdvanceEnum.Writing))
				{
					rankData[i] *= 2;
				}

				if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(i, TechnologyAdvanceEnum.Literacy))
				{
					rankData[i] *= 2;
				}

				if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(i, TechnologyAdvanceEnum.University))
				{
					rankData[i] *= 2;
				}

				rankData[i] = this.parent.CommonTools.CheckValueRange(rankData[i], 0, 100);

				if (i == playerID)
				{
					// Instruction address 0x0000:0x13bd, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"{rankData[i]}%", 104, yPosition, 15);
				}
			}

			PrintPlayerRank(rankData, yPosition, "%");

			yPosition += 12;

			// Instruction address 0x0000:0x13f7, size: 5
			this.parent.DrawTools.DrawStringWithShadowToScreen0("Disease:", 8, yPosition, 15);

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				rankData[i] = (50 * citySizes[i]) / (citySizes[i] + cityGrowthCounts[i]);

				if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(i, TechnologyAdvanceEnum.Medicine))
				{
					rankData[i] /= 2;
				}

				cityGrowthCounts[i] = 1500 / (rankData[i] + 20);

				if (i == playerID)
				{
					// Instruction address 0x0000:0x14a5, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"{rankData[i]}%", 104, yPosition, 15);
				}
			}

			PrintPlayerRank(rankData, -yPosition, "%");

			yPosition += 12;

			// Instruction address 0x0000:0x14e2, size: 5
			this.parent.DrawTools.DrawStringWithShadowToScreen0("Pollution:", 8, yPosition, 15);

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				rankData[i] = pollutionValues[i];
				cityGrowthCounts[i] -= (10 * pollutionValues[i]) / citySizes[i];

				if (i == playerID)
				{
					// Instruction address 0x0000:0x155c, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"{rankData[i]}0 tons/year", 104, yPosition, 15);
				}
			}

			PrintPlayerRank(rankData, -yPosition, "0 tons");

			yPosition += 12;

			// Instruction address 0x0000:0x1596, size: 5
			this.parent.DrawTools.DrawStringWithShadowToScreen0("Life Expectancy:", 8, yPosition, 15);

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				rankData[i] = this.parent.CommonTools.CheckValueRange(cityGrowthCounts[i], 20, 99);

				if (i == playerID)
				{
					// Instruction address 0x0000:0x160e, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"{rankData[i]} years", 104, yPosition, 15);
				}
			}

			PrintPlayerRank(rankData, yPosition, " years");

			yPosition += 12;

			// Instruction address 0x0000:0x1645, size: 5
			this.parent.DrawTools.DrawStringWithShadowToScreen0("Family Size:", 8, yPosition, 15);

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				rankData[i] = ((40 * populationGrowthValues[i]) / citySizes[i]) + 20;

				if (i == playerID)
				{
					// Instruction address 0x0000:0x16fc, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"{rankData[i] / 10}.{rankData[i] % 10} children", 104, yPosition, 15);
				}

				rankData[i] /= 10;
			}

			PrintPlayerRank(rankData, yPosition, "");

			yPosition += 12;

			// Instruction address 0x0000:0x1749, size: 5
			this.parent.DrawTools.DrawStringWithShadowToScreen0("Military Service:", 8, yPosition, 15);

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				rankData[i] = (this.parent.GameData.Players[i].UnitCount * 10) / citySizes[i];

				if (i == playerID)
				{
					// Instruction address 0x0000:0x17ba, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"{rankData[i]} years", 104, yPosition, 15);
				}
			}

			PrintPlayerRank(rankData, yPosition, " years");

			yPosition += 12;

			// Instruction address 0x0000:0x17f1, size: 5
			this.parent.DrawTools.DrawStringWithShadowToScreen0("Annual Income:", 8, yPosition, 15);

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				if (30000 / (this.parent.GameData.Players[i].DiscoveredTechnologyCount + 1) <= incomeValues[i])
				{
					rankData[i] = (incomeValues[i] / citySizes[i]) * this.parent.GameData.Players[i].DiscoveredTechnologyCount;
				}
				else
				{
					rankData[i] = (incomeValues[i] * this.parent.GameData.Players[i].DiscoveredTechnologyCount) / citySizes[i];
				}

				if (i == playerID)
				{
					// Instruction address 0x0000:0x1869, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"{rankData[i]}$ per capita", 104, yPosition, 15);
				}
			}

			PrintPlayerRank(rankData, yPosition, "$");

			yPosition += 12;

			// Instruction address 0x0000:0x18c9, size: 5
			this.parent.DrawTools.DrawStringWithShadowToScreen0("Productivity:", 8, yPosition, 15);

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				rankData[i] = (productivityValues[i] * 10) / citySizes[i];

				if (i == playerID)
				{
					// Instruction address 0x0000:0x192b, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"{rankData[i]}", 104, yPosition, 15);
				}
			}

			PrintPlayerRank(rankData, yPosition, "");

			// Instruction address 0x0000:0x1953, size: 5
			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}

		/// <summary>
		/// Demographics report helper
		/// </summary>
		/// <param name="arrayPtr"></param>
		/// <param name="y"></param>
		/// <param name="text"></param>
		private void PrintPlayerRank(int[] rankData, int y, string text)
		{
			//this.oCPU.Log.EnterBlock($"F12_0000_1968({param1}, {yPos}, 0x{stringPtr:x4})");

			// function body
			int humanPlayerRank = 1;
			int maximumValue = -9999;
			int selectedPlayerID = this.parent.GameData.HumanPlayerID;

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				if ((this.parent.GameData.ActiveCivilizations & (0x1 << i)) != 0)
				{
					if (y < 0)
					{
						rankData[i] = -rankData[i];
					}

					if (rankData[i] > rankData[this.parent.GameData.HumanPlayerID])
					{
						humanPlayerRank++;
					}

					if (maximumValue < rankData[i])
					{
						maximumValue = rankData[i];
						selectedPlayerID = i;
					}
				}
			}

			// Instruction address 0x0000:0x1a64, size: 5
			this.parent.Graphics.F0_VGA_0599_DrawLine(this.parent.Var_aa_Screen0_Rectangle, 4, Math.Abs(y) - 3, 316, Math.Abs(y) - 3, 9);

			switch (humanPlayerRank)
			{
				case 1:
					// Instruction address 0x0000:0x1a84, size: 5
					this.parent.DrawTools.DrawStringWithShadow($"{humanPlayerRank}st", 192, Math.Abs(y), 15);
					break;

				case 2:
					// Instruction address 0x0000:0x1a84, size: 5
					this.parent.DrawTools.DrawStringWithShadow($"{humanPlayerRank}nd", 192, Math.Abs(y), 15);
					break;

				case 3:
					// Instruction address 0x0000:0x1a84, size: 5
					this.parent.DrawTools.DrawStringWithShadow($"{humanPlayerRank}rd", 192, Math.Abs(y), 15);
					break;

				default:
					// Instruction address 0x0000:0x1a84, size: 5
					this.parent.DrawTools.DrawStringWithShadow($"{humanPlayerRank}th", 192, Math.Abs(y), 15);
					break;
			}

			if (selectedPlayerID != this.parent.GameData.HumanPlayerID)
			{
				if (this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Diplomacy[selectedPlayerID].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished))
				{
					string stats = $"({this.parent.GameData.Players[selectedPlayerID].Nation}: {Math.Abs(maximumValue)}{text})";

					// Instruction address 0x0000:0x1b4a, size: 5
					this.parent.DrawTools.DrawStringToScreen0(
						stats, 318 - this.parent.DrawTools.GetStringWidth(stats), Math.Abs(y), this.parent.PlayerTextColours[selectedPlayerID]);
				}
			}
		}

		/// <summary>
		/// Shows Top Five Cities in the World window
		/// </summary>
		public void ShowTopFiveCitiesReport()
		{
			//this.oCPU.Log.EnterBlock("F3_0000_09ac_ShowTopFiveCitiesPopup()");

			// function body
			int[] cityIDs = new int[5];
			int[] cityScores = new int[5];

			for (int i = 0; i < 5; i++)
			{
				cityIDs[i] = -1;
				cityScores[i] = -1;
			}

			for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
			{
				if (this.parent.GameData.Cities[i].Status != CityStatusEnum.Invalid)
				{
					// Instruction address 0x0000:0x0a29, size: 5
					this.parent.CityWorker.F0_1d12_0045_ProcessCityState(i, -1);

					int cityScore = this.parent.GameData.Cities[i].ActualSize + this.parent.Var_70e2_CityHappyCitizenCount - this.parent.Var_70e4_CityUnhappyCitizenCount;

					for (int j = 1; j < 22; j++)
					{
						if (this.parent.GameData.WonderCityID[j] == i)
						{
							cityScore += 10;
						}
					}

					for (int j = 0; j < 5; j++)
					{
						if (cityScore > cityScores[j])
						{
							for (int k = 3; k >= j; k--)
							{
								cityScores[k + 1] = cityScores[k];
								cityIDs[k + 1] = cityIDs[k];
							}

							cityScores[j] = cityScore;
							cityIDs[j] = i;
							break;
						}
					}
				}
			}

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			// Instruction address 0x0000:0x0aac, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 3);

			// Instruction address 0x0000:0x0ac4, size: 5
			this.parent.DrawTools.DrawStringWithShadowToScreen0("The Top Five Cities in the World", 80, 12, 15);

			int y = 32;

			for (int i = 0; i < 5; i++)
			{
				if (cityScores[i] != -1)
				{
					int cityID = cityIDs[i];

					// Instruction address 0x0000:0x0b8e, size: 5
					this.parent.DrawTools.DrawCenteredStringToScreen0(
						$"{i + 1}. {this.parent.Actions.F0_2459_08c6_GetCityName(cityID)} " +
						$"({this.parent.GameData.Players[this.parent.GameData.Cities[cityID].PlayerID].Nationality})", 160, y + 3,
						this.parent.PlayerTextColours[this.parent.GameData.Cities[cityID].PlayerID]);

					// Instruction address 0x0000:0x0b9d, size: 5
					this.parent.CityWorker.F0_1d12_0045_ProcessCityState(cityID, -1);

					int wonderX = 48;

					// Instruction address 0x0000:0x0bc0, size: 5
					this.parent.CityWorker.F0_1d12_6ed4_DrawResources(cityID, 48, y + 10, this.parent.Var_e8b8, 160);

					// Instruction address 0x0000:0x0bd9, size: 5
					wonderX += this.parent.CommonTools.CheckValueRange(this.parent.GameData.Cities[cityID].ActualSize * 8, 0, 160) + 8;

					for (int j = 1; j < 22; j++)
					{
						if (this.parent.GameData.WonderCityID[j] == cityID)
						{
							if (wonderX < 293)
							{
								// Instruction address 0x0000:0x0c12, size: 5
								this.parent.CityWorker.F0_1d12_7045_DrawWonderOrImprovement(j + 24, wonderX, y + 12);
							}

							wonderX += 19;
						}
					}

					// Instruction address 0x0000:0x0c4b, size: 5
					this.parent.DrawTools.DrawRectangle(8, y, 303, 25, this.parent.PlayerTextColours[this.parent.GameData.Cities[cityID].PlayerID]);

					y += 32;
				}
			}

			// Instruction address 0x0000:0x0c63, size: 5
			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}

		/// <summary>
		/// Draws report screen with report name
		/// </summary>
		/// <param name="reportName"></param>
		/// <param name="fillMode"></param>
		public void F14_0000_001c_DrawReportScreen(string reportName, ushort fillMode)
		{
			//this.oCPU.Log.EnterBlock($"F14_0000_001c(0x{stringPtr:x4}, {mode})");

			// function body
			this.parent.CommonTools.ClearKeyboardAndMouseEvents();

			// Instruction address 0x0000:0x0032, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, fillMode);

			// Instruction address 0x0000:0x0049, size: 5
			this.parent.DrawTools.DrawCenteredStringToScreen0(reportName, 160, 2, 15);

			switch (this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].GovernmentType)
			{
				case GovernmentTypeEnum.Anarchy:
				case GovernmentTypeEnum.Despotism:
					this.parent.DrawTools.DrawCenteredStringToScreen0($"Empire of the {this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Nation}", 160, 10, 15);
					break;

				case GovernmentTypeEnum.Monarchy:
				case GovernmentTypeEnum.Communist:
					this.parent.DrawTools.DrawCenteredStringToScreen0($"Kingdom of the {this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Nation}", 160, 10, 15);
					break;

				case GovernmentTypeEnum.Republic:
				case GovernmentTypeEnum.Democracy:
					this.parent.DrawTools.DrawCenteredStringToScreen0($"Republic of the {this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Nation}", 160, 10, 15);
					break;
			}

			// Instruction address 0x0000:0x0131, size: 5
			this.parent.DrawTools.DrawCenteredStringToScreen0(
				$"{this.parent.Array_19b2_GovernmentTypeNames[(int)this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].GovernmentType]} " +
				$"{this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Name}: {this.parent.GameEngine.YearToString(this.parent.GameData.Year)}", 160, 18, 15);
		}

		/// <summary>
		/// Shows Science report
		/// </summary>
		/// <param name="playerID"></param>
		public void F14_0000_014b_ScienceReport(short playerID)
		{
			//this.oCPU.Log.EnterBlock($"F14_0000_014b_ScienceReport({playerID})");

			// function body
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			F14_0000_001c_DrawReportScreen("SCIENCE REPORT", 1);

			Player player = this.parent.GameData.Players[playerID];
			int progressBarValue = (player.DiscoveredTechnologyCount * ((this.parent.GameData.Year < 0) ? 1 : 2)) *
				Math.Max((parent.GameData.DifficultyLevel * 2) + this.parent.Var_d2de + 6, 11 - player.DiscoveredTechnologyCount);
			int progressBarSpacing = this.parent.CommonTools.CheckValueRange(2432 / (progressBarValue + 1), 1, 64);
			int progressBarWidth = this.parent.CommonTools.CheckValueRange(((progressBarSpacing * progressBarValue) / 8) + 8, 8, 304);
			int progressBarXStart = 160 - (progressBarWidth / 2);

			if (progressBarXStart > 40)
			{
				// Instruction address 0x0000:0x0226, size: 5
				this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19e8_Screen2_Rectangle, 280, 140, 40, 60, this.parent.Var_aa_Screen0_Rectangle, 278, 2);
			}

			// Instruction address 0x0000:0x0244, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, progressBarXStart, 25, progressBarWidth, 16, 9);

			int progress = this.parent.CommonTools.CheckValueRange(player.ResearchProgress, 0, progressBarValue);

			for (int i = 0; i < progress; i++)
			{
				// Instruction address 0x0000:0x0270, size: 5
				this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, progressBarXStart + (progressBarSpacing * i / 8), 33,
					this.parent.Array_d4ce[12]);
			}

			if (player.ResearchTechnologyID != -1)
			{
				string text = $"Researching {this.parent.GameData.TechnologyAdvances[player.ResearchTechnologyID].Name} ({progress}/{progressBarValue})";

				// Instruction address 0x0000:0x02df, size: 5
				this.parent.DrawTools.DrawCenteredStringToScreen0(text, 161, 26, 0);

				// Instruction address 0x0000:0x02f7, size: 5
				this.parent.DrawTools.DrawCenteredStringToScreen0(text, 160, 26, 15);
			}

			int yPosition = 42;
			int column = 0;

			for (int i = 0; i < this.parent.GameData.TechnologyAdvances.Length; i++)
			{
				// Instruction address 0x0000:0x0361, size: 5
				if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, this.parent.GameData.TechnologyAdvances[i].Value))
				{
					// Instruction address 0x0000:0x032f, size: 5
					this.parent.DrawTools.DrawStringToScreen0(this.parent.GameData.TechnologyAdvances[i].Name, ((column % 3) * 100) + 8, yPosition,
						(byte)((this.parent.GameData.GetFirstDiscoverer(i) != playerID) ? 11 : 15));

					column++;

					if ((column % 3) == 0)
					{
						yPosition += 7;
					}

					if (yPosition > 192)
						break;
				}
			}

			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}

		/// <summary>
		/// Shows Military Report window
		/// </summary>
		/// <param name="playerID"></param>
		public void F14_0000_03ad_MilitaryReport(short playerID)
		{
			//this.oCPU.Log.EnterBlock($"F14_0000_03ad_MilitaryStatus({playerID})");

			// function body
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			F14_0000_001c_DrawReportScreen("MILITARY STATUS", 1);

			int lineCount = 0;
			int yPosition = 32;

			for (int i = 0; i < 28; i++)
			{
				if (this.parent.GameData.Players[playerID].ActiveUnits[i] > 0 || this.parent.GameData.Players[playerID].UnitsInProduction[i] > 0)
				{
					// Instruction address 0x0000:0x0405, size: 5
					this.parent.Graphics.F0_VGA_0599_DrawLine(this.parent.Var_aa_Screen0_Rectangle, 36, yPosition - 2, 319, yPosition - 2, 9);

					// Instruction address 0x0000:0x0432, size: 5
					this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
						((lineCount & 0x1) * 16) + 2, yPosition - 4, this.parent.Array_d4ce[64 + (playerID * 32) + i]);

					lineCount++;

					// Instruction address 0x0000:0x0453, size: 5
					this.parent.DrawTools.DrawStringToScreen0(this.parent.GameData.Units[i].Name, 36, yPosition, 15);

					// Instruction address 0x0000:0x050d, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"({this.parent.GameData.Units[i].AttackStrength}/{this.parent.GameData.Units[i].DefenseStrength}/" +
						$"{this.parent.GameData.Units[i].MoveCount})", 112, yPosition, 11);

					if (this.parent.GameData.Players[playerID].ActiveUnits[i] > 0)
					{
						// Instruction address 0x0000:0x056c, size: 5
						this.parent.DrawTools.DrawStringToScreen0($"{this.parent.GameData.Players[playerID].ActiveUnits[i]} active", 168, yPosition, 15);
					}

					if (this.parent.GameData.Players[playerID].UnitsInProduction[i] > 0)
					{
						// Instruction address 0x0000:0x05cb, size: 5
						this.parent.DrawTools.DrawStringToScreen0($"{this.parent.GameData.Players[playerID].UnitsInProduction[i]} in production", 232, yPosition, 11);
					}

					yPosition += 9;
				}
			}

			// Instruction address 0x0000:0x0603, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19e8_Screen2_Rectangle, 160, 140, 40, 60, this.parent.Var_aa_Screen0_Rectangle, 278, 2);

			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);

			F14_0000_061f_MilitaryLossesReport(playerID);
		}

		/// <summary>
		/// Show military losses report
		/// </summary>
		/// <param name="playerID"></param>
		private void F14_0000_061f_MilitaryLossesReport(short playerID)
		{
			//this.oCPU.Log.EnterBlock($"F14_0000_061f({playerID})");

			// function body
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			F14_0000_001c_DrawReportScreen("MILITARY LOSSES", 4);

			int lineCount = 0;
			int yPosition = 28;

			for (int i = 0; i < 27; i++)
			{
				bool untiCategoryHasLosses = false;

				for (int j = 0; j < this.parent.GameData.PlayerCount; j++)
				{
					if (this.parent.GameData.Players[j].LostUnits[i] != 0)
					{
						untiCategoryHasLosses = true;
					}
				}

				if (untiCategoryHasLosses)
				{
					// Instruction address 0x0000:0x0692, size: 5
					this.parent.Graphics.F0_VGA_0599_DrawLine(this.parent.Var_aa_Screen0_Rectangle, 36, yPosition - 1, 319, yPosition - 1, 8);

					// Instruction address 0x0000:0x06bf, size: 5
					this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle,
						((lineCount & 1) * 16) + 2, yPosition - 4, this.parent.Array_d4ce[64 + (playerID * 32) + i]);

					lineCount++;

					// Instruction address 0x0000:0x06dc, size: 5
					this.parent.DrawTools.DrawStringToScreen0(this.parent.GameData.Units[i].Name, 36, yPosition, 15);

					if (this.parent.GameData.Players[playerID].LostUnits[i] > 0)
					{
						// Instruction address 0x0000:0x0737, size: 5
						this.parent.DrawTools.DrawStringToScreen0($"{this.parent.GameData.Players[playerID].LostUnits[i]}", 104, yPosition, 12);
					}

					int xPosition = 104;

					for (int j = 1; j < this.parent.GameData.PlayerCount; j++)
					{
						if (j != playerID)
						{
							xPosition += this.parent.GameData.IsBigGame ? 16 : 28;

							if (this.parent.GameData.Players[j].LostUnits[i] > 0)
							{
								// Instruction address 0x0000:0x07a2, size: 5
								this.parent.DrawTools.DrawStringToScreen0($"{this.parent.GameData.Players[j].LostUnits[i]}",
									xPosition, yPosition, this.parent.PlayerTextColours[j]);
							}
						}
					}

					yPosition += 7;
				}
			}

			// Instruction address 0x0000:0x07e0, size: 5
			this.parent.DrawTools.DrawRectangle(100, 25, 18, yPosition - 25, this.parent.PlayerTextColours[this.parent.GameData.HumanPlayerID]);

			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}

		/// <summary>
		/// Shows Trade report
		/// </summary>
		/// <param name="playerID"></param>
		public void F14_0000_07f1_TradeReport(short playerID)
		{
			//this.oCPU.Log.EnterBlock($"F14_0000_07f1_TradeReport({playerID})");

			// function body
			int[] maintenaceCostPerImprovement = new int[24];

			int costPerImprovementCoefficient = this.parent.GameData.DifficultyLevel / 2;

			// Instruction address 0x0000:0x080b, size: 5
			if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, TechnologyAdvanceEnum.Gunpowder))
			{
				costPerImprovementCoefficient++;
			}

			// Instruction address 0x0000:0x0821, size: 5
			if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, TechnologyAdvanceEnum.Combustion))
			{
				costPerImprovementCoefficient++;
			}

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			F14_0000_001c_DrawReportScreen("TRADE REPORT", 2);

			// Instruction address 0x0000:0x085f, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19e8_Screen2_Rectangle, 200, 140, 40, 60, this.parent.Var_aa_Screen0_Rectangle, 278, 2);

			// Instruction address 0x0000:0x0877, size: 5
			this.parent.DrawTools.DrawStringToScreen0("City Trade", 8, 32, 15);

			int discoveryPoints = 0;
			int totalIncome = 0;

			for (int i = 0; i < 24; i++)
			{
				maintenaceCostPerImprovement[i] = 0;
			}

			int yPosition = 40;

			for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
			{
				if (this.parent.GameData.Cities[i].Status != CityStatusEnum.Invalid && this.parent.GameData.Cities[i].PlayerID == playerID)
				{
					if (yPosition >= 180)
					{
						// Instruction address 0x0000:0x09fd, size: 5
						this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

						F14_0000_001c_DrawReportScreen("TRADE REPORT", 2);

						yPosition = 40;
					}

					// Instruction address 0x0000:0x0a1d, size: 5
					this.parent.CityWorker.F0_1d12_0045_ProcessCityState(i, -1);

					if (yPosition < 180)
					{
						// Instruction address 0x0000:0x0a5b, size: 5
						this.parent.DrawTools.DrawStringWithShadow(
							this.parent.LanguageTools.F0_2f4d_04f7_TrimStringToWidth(this.parent.Actions.F0_2459_08c6_GetCityName(i), 62), 16, yPosition, 15);
					}

					if ((this.parent.GameData.Cities[i].Status & CityStatusEnum.CivilDisorder) == CityStatusEnum.None)
					{
						// Instruction address 0x0000:0x08b2, size: 5
						if (yPosition < 180)
						{
							// Instruction address 0x0000:0x096f, size: 5
							this.parent.DrawTools.DrawStringToScreen0(
								$" {this.parent.Var_70da_Arr[3]}\\/{this.parent.Var_e17a}$/{this.parent.Var_70e6}~", 80, yPosition, 10);

							yPosition += 8;
						}

						totalIncome += this.parent.Var_e17a;
						discoveryPoints += this.parent.Var_70e6;
					}
					else
					{
						if (yPosition < 180)
						{
							// Instruction address 0x0000:0x096f, size: 5
							this.parent.DrawTools.DrawStringToScreen0(" \x008c(Disorder)", 80, yPosition, 10);

							yPosition += 8;
						}
					}

					for (int j = 1; j < 24; j++)
					{
						if ((this.parent.GameData.Cities[i].ImprovementFlags & (0x1 << j)) != 0)
						{
							maintenaceCostPerImprovement[j] += this.parent.GameData.GetImprovementType(j + 1).MaintenanceCost;

							if (j == 1)
							{
								maintenaceCostPerImprovement[j] += costPerImprovementCoefficient;
							}
						}
					}
				}
			}

			// Instruction address 0x0000:0x0ae0, size: 5
			this.parent.DrawTools.DrawStringToScreen0($"Total Income: {totalIncome}$", 8, yPosition + 4, 10);

			if (this.parent.CityWorker.F0_1d12_6c97_PlayerHasWonder(this.parent.GameData.HumanPlayerID, WonderEnum.SETIProgram))
			{
				discoveryPoints += discoveryPoints / 2;
			}

			if (discoveryPoints != 0 && yPosition < 180)
			{
				int turnsPerDiscovery;

				if (this.parent.GameData.Year < 0)
				{
					turnsPerDiscovery = (this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].DiscoveredTechnologyCount * 1 *
						(this.parent.GameData.DifficultyLevel * 2 + 6)) / discoveryPoints;
				}
				else if (this.parent.GameData.Year < 1750)
				{
					turnsPerDiscovery = (this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].DiscoveredTechnologyCount * 2 *
						(this.parent.GameData.DifficultyLevel * 2 + 6)) / discoveryPoints;
				}
				else
				{
					turnsPerDiscovery = (this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].DiscoveredTechnologyCount * 3 *
						(this.parent.GameData.DifficultyLevel * 2 + 6)) / discoveryPoints;
				}

				// Instruction address 0x0000:0x0ba7, size: 5
				this.parent.DrawTools.DrawStringToScreen0($"Discoveries: {turnsPerDiscovery} turns", 8, yPosition + 12, 10);
			}

			// Instruction address 0x0000:0x0bbf, size: 5
			this.parent.DrawTools.DrawStringToScreen0("Maintenance Costs", 160, 32, 15);

			yPosition = 40;
			int totalCost = 0;

			for (int i = 0; i < 24; i++)
			{
				if (maintenaceCostPerImprovement[i] != 0)
				{
					if (i != 1)
					{
						if (yPosition < 180)
						{
							// Instruction address 0x0000:0x0c8f, size: 5
							this.parent.DrawTools.DrawStringToScreen0(
								$"{maintenaceCostPerImprovement[i] / this.parent.GameData.GetImprovementType(i + 1).MaintenanceCost}" +
								$" {this.parent.GameData.GetImprovementType(i + 1).Name}, {maintenaceCostPerImprovement[i]}$", 160, yPosition, 14);

							yPosition += 8;
						}
					}
					else
					{
						if (yPosition < 180)
						{
							// Instruction address 0x0000:0x0c8f, size: 5
							this.parent.DrawTools.DrawStringToScreen0(
								$"{maintenaceCostPerImprovement[i] / costPerImprovementCoefficient}" +
								$" {this.parent.GameData.GetImprovementType(i + 1).Name}, {maintenaceCostPerImprovement[i]}$", 160, yPosition, 14);

							yPosition += 8;
						}
					}

					totalCost += maintenaceCostPerImprovement[i];
				}
			}

			// Instruction address 0x0000:0x0d2d, size: 5
			this.parent.DrawTools.DrawStringToScreen0($"Total Cost: {totalCost}$", 160, yPosition + 4, 14);

			yPosition += 12;

			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}

		/// <summary>
		/// Shows Intelligence report
		/// </summary>
		public void F14_0000_0d43_IntelligenceReport()
		{
			//this.oCPU.Log.EnterBlock("F14_0000_0d43_IntelligenceReport()");

			// function body
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			// The original's report has 7 civilizations with room for two lines of treaties and wars each. In a big game there are
			// 5 on a page, with three lines
			int rowHeight = this.parent.GameData.IsBigGame ? 32 : 24;
			int rowsPerPage = this.parent.GameData.IsBigGame ? 5 : 7;
			int firstPlayerID = 1;

			while (firstPlayerID < this.parent.GameData.PlayerCount)
			{
				firstPlayerID = ShowIntelligencePage(firstPlayerID, rowHeight, rowsPerPage);
			}

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}

		/// <summary>
		/// Shows a page of the Intelligence report until it is closed
		/// </summary>
		/// <returns>The first player of the next page, or the number of players when there is none</returns>
		private int ShowIntelligencePage(int firstPlayerID, int rowHeight, int rowsPerPage)
		{
			F14_0000_001c_DrawReportScreen("INTELLIGENCE REPORT", 1);

			int activePlayerCount = 0;
			int[] embassyPlayerIDs = new int[this.parent.GameData.PlayerCount];
			int yPosition = 32;
			int nextPlayerID = this.parent.GameData.PlayerCount;

			for (int i = firstPlayerID; i < this.parent.GameData.PlayerCount; i++)
			{
				if ((this.parent.GameData.ActiveCivilizations & (0x1 << i)) != 0 && activePlayerCount == rowsPerPage)
				{
					nextPlayerID = i;
					break;
				}

				if ((this.parent.GameData.ActiveCivilizations & (0x1 << i)) != 0)
				{
					yPosition = activePlayerCount * rowHeight + 32;

					// Instruction address 0x0000:0x1024, size: 5
					this.parent.Graphics.F0_VGA_0599_DrawLine(this.parent.Var_aa_Screen0_Rectangle, 4, yPosition - 2, 316, yPosition - 2, 9);

					if (i == this.parent.GameData.HumanPlayerID ||
						this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Diplomacy[i].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished) ||
						(this.parent.GameData.RuleDebugFlags & RuleDebugFlagEnum.Bit1) != RuleDebugFlagEnum.None)
					{
						// Instruction address 0x0000:0x0ddd, size: 5
						this.parent.DrawTools.DrawStringWithShadow($"{this.parent.GameData.Players[i].Nation}: {this.parent.GameData.Players[i].Name}",
							8, yPosition, 15);

						if (this.parent.GameData.DifficultyLevel <= 1)
						{
							this.parent.DrawTools.DrawStringToScreen0(
								$"{this.parent.Array_1966_GovernmentNames[(int)this.parent.GameData.Players[i].GovernmentType]}, " +
								$"{this.parent.GameData.Players[i].Coins}$, {this.parent.GameData.Players[i].UnitCount} units.",
								160, yPosition, this.parent.PlayerTextColours[i]);
						}
						else
						{
							this.parent.DrawTools.DrawStringToScreen0(
								$"{this.parent.Array_1966_GovernmentNames[(int)this.parent.GameData.Players[i].GovernmentType]}, " +
								$"{this.parent.GameData.Players[i].Coins}$", 160, yPosition, this.parent.PlayerTextColours[i]);
						}

						yPosition += 8;

						int xOffset = 16;

						for (int j = 1; j < this.parent.GameData.PlayerCount; j++)
						{
							if (xOffset > 240)
							{
								xOffset = 16;
								yPosition += 8;
							}

							if (this.parent.GameData.IsBigGame && yPosition >= (activePlayerCount * rowHeight) + 64)
							{
								// no room for more than nine
								break;
							}

							if (this.parent.GameData.Players[i].Diplomacy[j].HasFlag(DiplomacyFlagsEnum.Peace))
							{
								if (!this.parent.GameData.Players[i].Diplomacy[j].HasFlag(DiplomacyFlagsEnum.Allied))
								{
									// Instruction address 0x0000:0x0ece, size: 5
									this.parent.DrawTools.DrawStringToScreen0($"{this.parent.GameData.Players[j].Nation}:\x008f PEACE", xOffset, yPosition, 7);
								}
								else
								{
									// Instruction address 0x0000:0x0ece, size: 5
									this.parent.DrawTools.DrawStringToScreen0($"{this.parent.GameData.Players[j].Nation}:\x008f ALLIED", xOffset, yPosition, 7);
								}

								xOffset += 96;
							}

							if ((this.parent.GameData.Players[i].Diplomacy[j] & (DiplomacyFlagsEnum.Contact | DiplomacyFlagsEnum.Peace)) == DiplomacyFlagsEnum.Contact)
							{
								// Instruction address 0x0000:0x0f0e, size: 5
								this.parent.DrawTools.DrawStringToScreen0($"{this.parent.GameData.Players[j].Nation}:\x008c WAR", xOffset, yPosition, 7);

								xOffset += 96;
							}
						}

						embassyPlayerIDs[activePlayerCount] = i;

						activePlayerCount++;

						if (i != this.parent.GameData.HumanPlayerID)
						{
							// Instruction address 0x0000:0x0fe3, size: 5
							this.parent.DrawTools.DrawFilledRectangleWithCenteredText(281, (activePlayerCount - 1) * rowHeight + 44, 318, (activePlayerCount - 1) * rowHeight + 53,
								$"INFO{activePlayerCount}", this.parent.PlayerTextColours[i]);
						}

					}
					else
					{
						// Instruction address 0x0000:0x106b, size: 5
						this.parent.DrawTools.DrawStringToScreen0("No embassy established.", 96, yPosition, this.parent.PlayerTextColours[i]);

						embassyPlayerIDs[activePlayerCount] = -1;

						activePlayerCount++;
					}
				}
			}

			bool hasInfoData = true;

			while (hasInfoData)
			{
				MouseEvent mouseEvent;

				while ((mouseEvent = this.parent.GetMouseEvent()).Buttons == MouseButtonsEnum.None && this.parent.kbhit() == 0)
				{
					Thread.Sleep(10);
				}

				hasInfoData = false;
				int selectedPlayerID = -1;

				// Instruction address 0x0000:0x1098, size: 5
				if (this.parent.kbhit() != 0)
				{
					// Instruction address 0x0000:0x10a1, size: 5
					selectedPlayerID = this.parent.CommonTools.GetNavigationKey();

					if (selectedPlayerID > '0' && selectedPlayerID < '8')
					{
						selectedPlayerID -= '1';
					}
					else
					{
						selectedPlayerID = -1;
					}
				}

				if (selectedPlayerID == -1 && mouseEvent.Buttons == MouseButtonsEnum.Left && mouseEvent.Position.X > 281)
				{
					selectedPlayerID = (mouseEvent.Position.Y - 28) / rowHeight;
				}

				if (selectedPlayerID >= 0 && selectedPlayerID < activePlayerCount)
				{
					selectedPlayerID = embassyPlayerIDs[selectedPlayerID];

					if (selectedPlayerID != -1 && selectedPlayerID != this.parent.GameData.HumanPlayerID &&
						(this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Diplomacy[selectedPlayerID].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished) ||
							(this.parent.GameData.RuleDebugFlags & RuleDebugFlagEnum.Bit1) != RuleDebugFlagEnum.None))
					{
						F14_0000_1164_IntelligenceReport(selectedPlayerID);

						hasInfoData = true;
					}
				}

				// Instruction address 0x0000:0x111a, size: 5
				this.parent.CommonTools.ClearKeyboardAndMouseEvents();
			}

			return nextPlayerID;
		}

		/// <summary>
		/// Shows detailed Intelligence report for specific player
		/// </summary>
		/// <param name="playerID"></param>
		public void F14_0000_1164_IntelligenceReport(int playerID)
		{
			//this.oCPU.Log.EnterBlock($"F14_0000_1164({playerID})");

			// function body
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			F14_0000_001c_DrawReportScreen("INTELLIGENCE REPORT", 1);

			int yPosition = 32;

			// Instruction address 0x0000:0x11b4, size: 5
			this.parent.DrawTools.DrawStringWithShadow($"Subject: the {this.parent.GameData.Players[playerID].Nation}", 16, 32, 15);

			yPosition += 12;

			// Instruction address 0x0000:0x1215, size: 5
			this.parent.DrawTools.DrawStringToScreen0(
				$"Leader:\x008f {this.parent.Array_19b2_GovernmentTypeNames[(int)this.parent.GameData.Players[playerID].GovernmentType]} " +
				$"{this.parent.GameData.Players[playerID].Name}", 16, yPosition, 9);

			yPosition += 8;

			if (this.parent.GameData.Nations[this.parent.GameData.Players[playerID].NationalityID].Mood == 1)
			{
				// Instruction address 0x0000:0x1240, size: 5
				this.parent.DrawTools.DrawStringToScreen0("Aggressive", 24, yPosition, 7);

				yPosition += 8;
			}

			if (this.parent.GameData.Nations[this.parent.GameData.Players[playerID].NationalityID].Mood == -1)
			{
				// Instruction address 0x0000:0x1270, size: 5
				this.parent.DrawTools.DrawStringToScreen0("Friendly", 24, yPosition, 7);

				yPosition += 8;
			}

			if (this.parent.GameData.Nations[this.parent.GameData.Players[playerID].NationalityID].Policy == 1)
			{
				// Instruction address 0x0000:0x12a0, size: 5
				this.parent.DrawTools.DrawStringToScreen0("Expansionistic", 24, yPosition, 7);

				yPosition += 8;
			}

			if (this.parent.GameData.Nations[this.parent.GameData.Players[playerID].NationalityID].Policy == -1)
			{
				// Instruction address 0x0000:0x12d0, size: 5
				this.parent.DrawTools.DrawStringToScreen0("Perfectionist", 24, yPosition, 7);

				yPosition += 8;
			}

			if (this.parent.GameData.Nations[this.parent.GameData.Players[playerID].NationalityID].Ideology == 1)
			{
				// Instruction address 0x0000:0x1300, size: 5
				this.parent.DrawTools.DrawStringToScreen0("Civilized", 24, yPosition, 7);

				yPosition += 8;
			}

			if (this.parent.GameData.Nations[this.parent.GameData.Players[playerID].NationalityID].Ideology == -1)
			{
				// Instruction address 0x0000:0x1330, size: 5
				this.parent.DrawTools.DrawStringToScreen0("Militaristic", 24, yPosition, 7);

				yPosition += 8;
			}

			yPosition += 4;

			int capitalCityID = -1;

			for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
			{
				if (this.parent.GameData.Cities[i].PlayerID == playerID &&
					this.parent.GameData.Cities[i].Status != CityStatusEnum.Invalid &&
					this.parent.GameData.Cities[i].HasImprovement(ImprovementEnum.Palace))
				{
					capitalCityID = i;
				}
			}

			// Instruction address 0x0000:0x13a4, size: 5
			this.parent.DrawTools.DrawStringToScreen0($"Capital:\x008f {this.parent.Actions.F0_2459_08c6_GetCityName(capitalCityID)}", 16, yPosition, 9);

			yPosition += 8;

			// Instruction address 0x0000:0x13ea, size: 5
			this.parent.DrawTools.DrawStringToScreen0(
				$"Government:\x008f {this.parent.Array_1966_GovernmentNames[(int)this.parent.GameData.Players[playerID].GovernmentType]}", 16, yPosition, 9);

			yPosition += 8;

			// Instruction address 0x0000:0x1446, size: 5
			this.parent.DrawTools.DrawStringToScreen0($"Treasury:\x008f {this.parent.GameData.Players[playerID].Coins}$", 16, yPosition, 9);

			yPosition += 8;

			if (this.parent.GameData.DifficultyLevel <= 1 || (this.parent.GameData.RuleDebugFlags & RuleDebugFlagEnum.Bit1) != RuleDebugFlagEnum.None)
			{
				// Instruction address 0x0000:0x14a9, size: 5
				this.parent.DrawTools.DrawStringToScreen0($"Military:\x008f {this.parent.GameData.Players[playerID].UnitCount} Units.", 16, yPosition, 9);

				yPosition += 12;
			}

			// Instruction address 0x0000:0x14c4, size: 5
			this.parent.DrawTools.DrawStringToScreen0("Foreign Affairs:", 16, yPosition, 9);

			yPosition += 8;

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				if (this.parent.GameData.Players[playerID].Diplomacy[i].HasFlag(DiplomacyFlagsEnum.Contact))
				{
					StringBuilder relationship = new();

					if (this.parent.GameData.Players[playerID].Diplomacy[i].HasFlag(DiplomacyFlagsEnum.Peace))
					{
						// Instruction address 0x0000:0x14f0, size: 5
						relationship.Append("At\x008f PEACE");
					}

					if ((this.parent.GameData.Players[playerID].Diplomacy[i] & (DiplomacyFlagsEnum.Contact | DiplomacyFlagsEnum.Peace)) == DiplomacyFlagsEnum.Contact)
					{
						// Instruction address 0x0000:0x1516, size: 5
						relationship.Append("At\x008c WAR");
					}

					// Instruction address 0x0000:0x1539, size: 5
					relationship.Append($"\x0087 with the {this.parent.GameData.Players[i].Nation}.");

					// Instruction address 0x0000:0x1570, size: 5
					this.parent.DrawTools.DrawStringToScreen0(relationship.ToString(), 24, yPosition, 7);

					yPosition += 8;
				}
			}

			yPosition += 4;

			// Instruction address 0x0000:0x159b, size: 5
			this.parent.DrawTools.DrawStringToScreen0("Technologies:", 16, yPosition, 9);

			yPosition += 8;

			for (int i = 71; i >= 0; i--)
			{
				if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, (TechnologyAdvanceEnum)i))
				{
					// Instruction address 0x0000:0x15d3, size: 5
					this.parent.DrawTools.DrawStringToScreen0(this.parent.GameData.TechnologyAdvances[i].Name, 24, yPosition, 7);

					yPosition += 8;

					if (yPosition >= 192) break;
				}
			}

			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}

		/// <summary>
		/// Shows Attitude report
		/// </summary>
		/// <param name="playerID"></param>
		public void F14_0000_15f4_AttitudeReport(short playerID)
		{
			//this.oCPU.Log.EnterBlock($"F14_0000_15f4_AttitudeReport({playerID})");

			// function body
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			F14_0000_001c_DrawReportScreen("ATTITUDE SURVEY", 9);

			int populationCount = 0;
			int happyCitizenCount = 0;
			int unhappyCitizenCount = 0;
			int yPosition = 32;
			int playerCount = 0;

			for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
			{
				if (this.parent.GameData.Cities[i].Status != CityStatusEnum.Invalid && this.parent.GameData.Cities[i].PlayerID == playerID)
				{
					if (yPosition > 190)
					{
						// Instruction address 0x0000:0x1646, size: 5
						this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

						F14_0000_001c_DrawReportScreen("ATTITUDE SURVEY", 9);

						yPosition = 32;
					}

					// Instruction address 0x0000:0x1666, size: 5
					this.parent.CityWorker.F0_1d12_0045_ProcessCityState(i, -1);

					// Instruction address 0x0000:0x169d, size: 5
					this.parent.DrawTools.DrawStringToScreen0($"{this.parent.Actions.F0_2459_08c6_GetCityName(i)}:", 16, yPosition, 15);

					int xPosition = 80 + (playerCount & 0x7);

					// Instruction address 0x0000:0x16c6, size: 5
					this.parent.CityWorker.F0_1d12_6ed4_DrawResources(i, xPosition, yPosition - 3, this.parent.Var_e8b8, 124);

					xPosition = 212;

					// Instruction address 0x0000:0x16ec, size: 5
					this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 212, yPosition - 1, 90, 10, 11);

					for (int j = 0; j < 24; j++)
					{
						if (((this.parent.GameData.Cities[i].ImprovementFlags & (0x1 << j)) & 0x2618) != 0)
						{
							// Instruction address 0x0000:0x1721, size: 5
							this.parent.CityWorker.F0_1d12_7045_DrawWonderOrImprovement(j + 1, xPosition, yPosition - 1);

							xPosition += 18;
						}
					}

					populationCount += this.parent.GameData.Cities[i].ActualSize;
					happyCitizenCount += this.parent.Var_70e2_CityHappyCitizenCount;
					unhappyCitizenCount += this.parent.Var_70e4_CityUnhappyCitizenCount;

					playerCount += 4;
					yPosition += 10;
				}
			}

			if (populationCount == 0)
			{
				populationCount++;
			}

			// Instruction address 0x0000:0x180c, size: 5
			this.parent.DrawTools.DrawStringToScreen0(
				$"Population: {this.parent.GameEngine.PopulationValueToString(this.parent.GameEngine.GetPlayerPopulationCount(playerID))}" +
				$" Happy:{Percent(happyCitizenCount, populationCount)}" +
				$"% Content:{Percent(populationCount - happyCitizenCount - unhappyCitizenCount, populationCount)}" +
				$"% Unhappy:{Percent(unhappyCitizenCount, populationCount)}%",
				16, yPosition + 8, 15);

			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}

		/// <summary>
		/// Shows City status report
		/// </summary>
		/// <param name="playerID"></param>
		/// <summary>
		/// A share in percent, as the original works it out (F14_0000_181d): from 300 citizens on in tenths, so as not to overflow
		/// </summary>
		private static int Percent(int part, int total) => (part < 300) ? (100 * part) / total : (10 * part) / (total / 10);

		public void F14_0000_186f_CityStatusReport(short playerID)
		{
			//this.oCPU.Log.EnterBlock($"F14_0000_186f_CityStatus({playerID})");

			// function body
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			F14_0000_001c_DrawReportScreen("CITY STATUS", 8);

			int yPosition = 32;

			for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
			{
				if (this.parent.GameData.Cities[i].Status != CityStatusEnum.Invalid && this.parent.GameData.Cities[i].PlayerID == playerID)
				{
					if (yPosition >= 192)
					{
						// Instruction address 0x0000:0x1992, size: 5
						this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

						F14_0000_001c_DrawReportScreen("CITY STATUS", 8);

						yPosition = 32;
					}

					// Instruction address 0x0000:0x19b2, size: 5
					this.parent.CityWorker.F0_1d12_0045_ProcessCityState(i, -1);

					// Instruction address 0x0000:0x19d9, size: 5
					this.parent.DrawTools.DrawStringToScreen0(this.parent.Actions.F0_2459_08c6_GetCityName(i), 8, yPosition, 15);

					// Instruction address 0x0000:0x1ac3, size: 5
					// as the original: the size, then '{' is a sign for food, '|' for shields and '}' for trade
					this.parent.DrawTools.DrawStringToScreen0(
						$"{this.parent.GameData.Cities[i].ActualSize}-{this.parent.Var_70da_Arr[0]}{{ {this.parent.Var_70da_Arr[1]}| {this.parent.Var_70da_Arr[2]}}}", 80, yPosition, 15);

					if (this.parent.GameData.Cities[i].CurrentProductionID < 0)
					{
						this.parent.DrawTools.DrawStringToScreen0(
							$"{this.parent.LanguageTools.F0_2f4d_04f7_TrimStringToWidth(this.parent.GameData.GetImprovementType(-this.parent.GameData.Cities[i].CurrentProductionID).Name, 96)}" +
							$"\x0087 ({this.parent.GameData.Cities[i].ShieldsCount}/{(10 * this.parent.GameData.GetImprovementType(-this.parent.GameData.Cities[i].CurrentProductionID).Cost)})",
							172, yPosition, 15);
						yPosition += 8;
					}
					else if (this.parent.GameData.Cities[i].CurrentProductionID < 64)
					{
						this.parent.DrawTools.DrawStringToScreen0(
							$"{this.parent.GameData.Units[this.parent.GameData.Cities[i].CurrentProductionID].Name}\x0087 " +
							$"({this.parent.GameData.Cities[i].ShieldsCount}/" +
							$"{(10 * this.parent.GameData.Units[this.parent.GameData.Cities[i].CurrentProductionID].Cost)})", 172, yPosition, 15);

						yPosition += 8;
					}
					else
					{
						// Print what, there is nothing in the buffer!
						// this.parent.DrawTools.DrawStringToScreen0(0xba06, 172, local_6, 15);
						yPosition += 8;
					}
				}
			}

			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}
	}
}
