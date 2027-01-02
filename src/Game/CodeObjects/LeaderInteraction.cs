using OpenCiv1.Graphics;
using System.Text;

namespace OpenCiv1
{
	public class LeaderInteraction
	{
		private OpenCiv1Game parent;

		private int[] Array_3a94 = { 8, 0, 1, 2, 2, 4, 4, 4, 2, 2, 12, 13, 9, 10, 10, 10, 9, 11 };
		private int[] Array_3aa6 = { 0, 0, 0, 2, 3, 4, 5, 4, 3, 2, 5, 5, 7, 10, 11, 10, 7, 11 };
		private int[] Array_3ab8 = { 0, 1, -1, 1, 1, 1, 0, 1, 1, -1, 1, -2, 1, 1, 0, 1, -1, -3 };
		private int[] Array_3afe = { 41, 199, 1, 239 };
		private int Var_67e8 = 0;
		private bool Var_67ea_ResourcesLoaded = false;
		private int Var_67ec_GovernmentFontID = 0;
		private bool Var_67ee_PlayerHasInvention = false;
		private int Var_67f2 = 0;
		private int Var_67f4 = 0;
		private int Var_67f6 = 0;
		private int Var_67f8_LeaderID = 0;
		private bool Var_67fa = false;
		private int Var_6b8e = 0;
		private int Var_7ef4 = 0;
		private int[,] Array_7efe = new int[14, 2];
		private int[,] Array_804e = new int[4, 3];
		private int Var_b1e6 = -1;
		public int Var_d76c = 0;
		private bool testMeetingDone = false;

		public LeaderInteraction(OpenCiv1Game parent)
		{
			this.parent = parent;

			for (int i = 0; i < 14; i++)
			{
				for (int j = 0; j < 2; j++)
				{
					this.Array_7efe[i, j] = -1;
				}
			}

			for (int i = 0; i < 4; i++)
			{
				for (int j = 0; j < 3; j++)
				{
					this.Array_804e[i, j] = -1;
				}
			}
		}

		/// <summary>
		/// Handles meeting with another leader
		/// </summary>
		/// <param name="playerID"></param>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <param name="flag"></param>
		public void MeetTheLeader(int playerID, int visitingPlayerID, int x, int y, bool flag)
		{
			// this.CPU.Log.EnterBlock($"F6_0000_0000({playerID}, {x}, {y}, {param4})");

			// function body
			Player player = this.parent.GameData.Players[playerID];
			Player visitingPlayer = this.parent.GameData.Players[visitingPlayerID];
			int contactPlayerCount = player.ContactPlayerCount;

			this.parent.MapManagement.F0_2aea_1601_UpdateVisibleCellStatus(x, y);
			this.parent.MapManagement.F0_2aea_11d4_DrawCellWithUnit(x, y);

			if (player.NationalityID == 14)
			{
				// !!! Need to implement leader pronouns for this to work!
			}

			if (!flag)
			{
				player.ContactPlayerCount = this.parent.GameData.TurnCount;
			}

			bool visitingPlayerWeaker = false;
			int visitingPlayerStrengthRating = 0;
			int playerStrength = 0;
			int playerAttitude = 1;

			this.parent.Var_d804 = 0;
			this.parent.Var_3934 = flag ? 1 : 0;
			this.Var_6b8e = 0;

			for (int i = 1; i < 15; i++)
			{
				if (player.Continents[i].CityCount > ((player.CityCount <= 1) ? 0 : 1) && visitingPlayer.Continents[i].Defense > player.Continents[i].Attack)
				{
					visitingPlayerStrengthRating += (visitingPlayer.Continents[i].Defense * ((this.parent.GameData.DifficultyLevel != 0) ? 2 : 4)) / (player.Continents[i].Attack + 1);
				}
				else
				{
					if (visitingPlayer.Continents[i].Attack != 0 && player.Continents[i].Attack != 0)
					{
						visitingPlayerWeaker = true;
					}

					if (visitingPlayer.Continents[i].CityCount != 0)
					{
						if (player.Continents[i].CityCount > 1)
						{
							playerStrength += player.Continents[i].Defense - visitingPlayer.Continents[i].Defense;
						}
						else
						{
							playerStrength += player.Continents[i].Defense;
						}
					}
					else if (player.Continents[i].CityCount != 0)
					{
						playerStrength += (player.Continents[i].Attack - visitingPlayer.Continents[i].Defense) / 2;
					}
					else
					{
						playerStrength += (player.Continents[i].Defense - visitingPlayer.Continents[i].Defense) / 4;
					}
				}
			}

			bool visitingPlayerLowRanking = false;

			if (visitingPlayer.Ranking >= this.parent.GameData.BestRanking && visitingPlayer.CityCount > 4 && player.CityCount > 1 && visitingPlayer.ActiveUnits[(int)UnitTypeEnum.Nuclear] == 0 &&
				this.parent.GameData.TurnCount > 200)
			{
				visitingPlayerLowRanking = true;
			}

			// the leader late in the game, or a player the leader has a vendetta against and can beat, gets threatened
			// (the original tests visitingPlayerLowRanking itself here: with it negated, nearly every first meeting was a threat and war)
			if (visitingPlayerLowRanking || (player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Vendetta) && player.MilitaryPower * 3 > visitingPlayer.MilitaryPower))
			{
				if (visitingPlayer.ActiveUnits[(int)UnitTypeEnum.Nuclear] == 0)
				{
					visitingPlayerWeaker = true;
					playerStrength = this.parent.CommonTools.CheckValueRange(playerStrength, player.Ranking * 10, 9999);
					visitingPlayerStrengthRating = 0;
				}
			}
		
			if (player.ActiveUnits[(int)UnitTypeEnum.Nuclear] != 0)
			{
				player.Diplomacy[visitingPlayerID] |= DiplomacyFlagsEnum.TributeDemanded;
			}

			if (player.ActiveUnits[(int)UnitTypeEnum.Nuclear] != 0 && visitingPlayer.ActiveUnits[(int)UnitTypeEnum.Nuclear] == 0)
			{
				visitingPlayerWeaker = true;
				playerStrength = this.parent.CommonTools.CheckValueRange(playerStrength, 100, 9999);
			}

			if (visitingPlayer.ActiveUnits[(int)UnitTypeEnum.Nuclear] != 0)
			{
				if (player.ActiveUnits[(int)UnitTypeEnum.Nuclear] == 0)
				{
					visitingPlayerStrengthRating = 4;
				}
				else
				{
					playerStrength = player.ActiveUnits[(int)UnitTypeEnum.Nuclear] * (playerStrength / 2) / visitingPlayer.ActiveUnits[(int)UnitTypeEnum.Nuclear];
				}
			}

			if (visitingPlayerStrengthRating != 0)
			{
				visitingPlayerWeaker = false;
				playerAttitude = 0;
			}

			if (this.parent.CityWorker.F0_1d12_6c97_PlayerHasWonder(visitingPlayerID, WonderEnum.GreatWall) || 
				this.parent.CityWorker.F0_1d12_6c97_PlayerHasWonder(visitingPlayerID, WonderEnum.UnitedNations))
			{
				visitingPlayerLowRanking = false;
				visitingPlayerWeaker = false;

				if (contactPlayerCount == -2)
				{
					contactPlayerCount = -1;
				}
			}

			if (player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Vendetta))
			{
				playerStrength *= 2;
			}
			else
			{
				if (contactPlayerCount == -2)
				{
					playerStrength /= 4;
				}
			}

			// Instruction address 0x0000:0x03e2, size: 5
			playerStrength = this.parent.CommonTools.CheckValueRange((playerStrength * (this.parent.GameData.DifficultyLevel + 1)) / 32, 0, 20) * 50;

			if (playerStrength > visitingPlayer.Coins && playerStrength <= visitingPlayer.Coins * 2 && visitingPlayer.Coins >= 50)
			{
				playerStrength = (visitingPlayer.Coins / 50) * 50;
			}

			if (player.ActiveUnits[(int)UnitTypeEnum.Nuclear] != 0)
			{
				if (!player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.TributeDemanded) && visitingPlayer.Coins < playerStrength)
				{
					playerStrength = (visitingPlayer.Coins / 50) * 50;
				}
			
				player.Diplomacy[visitingPlayerID] |= DiplomacyFlagsEnum.TributeDemanded;
			}

			if (playerStrength == 0 || player.MilitaryPower * 3 < visitingPlayer.MilitaryPower)
			{
				visitingPlayerWeaker = false;
			}

			if (visitingPlayerWeaker)
			{
				playerAttitude = 2;
			}

			if (!visitingPlayerWeaker && player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Allied))
			{
				playerAttitude = 0;
			}
		
			bool visitingPlayerWeakerOldValue = visitingPlayerWeaker;
			int playerAlliesStrengthRating = 0;

			if (player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Vendetta))
			{
				playerAlliesStrengthRating = -2;
			}

			int breakTreatyWithPlayerID = -1;

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				if (i != visitingPlayerID)
				{
					if ((player.Diplomacy[i] & (DiplomacyFlagsEnum.Contact | DiplomacyFlagsEnum.Peace)) == DiplomacyFlagsEnum.Contact)
					{
						if (player.MilitaryPower < this.parent.GameData.Players[i].MilitaryPower * 4)
						{
							playerAlliesStrengthRating++;
						}

						if (this.parent.GameData.Players[i].MilitaryPower > player.MilitaryPower)
						{
							playerAlliesStrengthRating++;
						}

						if (visitingPlayer.Diplomacy[i].HasFlag(DiplomacyFlagsEnum.Peace))
						{
							breakTreatyWithPlayerID = i;
						}
					}
				}
			}

			playerAlliesStrengthRating -= this.parent.GameData.Nations[player.NationalityID].Mood;

			if (visitingPlayer.MilitaryPower < player.MilitaryPower)
			{
				playerAlliesStrengthRating--;
			}

			if ((player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Peace) ? 0 : 1) < playerAlliesStrengthRating)
			{
				if (!visitingPlayerLowRanking)
				{
					visitingPlayerWeaker = false;

					if (this.parent.GameRNG.Next(2) != 0)
					{
						playerStrength = 0;
					}
				}
			}

			if (player.GovernmentType != GovernmentTypeEnum.Anarchy &&
				player.GovernmentType != GovernmentTypeEnum.Despotism &&
				player.GovernmentType != GovernmentTypeEnum.Monarchy &&
				player.GovernmentType != GovernmentTypeEnum.Communist &&
				visitingPlayerWeaker && !player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Vendetta))
			{
				if (visitingPlayer.MilitaryPower * 3 > player.MilitaryPower * 2 && !visitingPlayerLowRanking)
				{
					visitingPlayerWeaker = false;
				}
				else
				{
					this.parent.Diplomacy.F0_2517_04a1_ChangeCurrentGovernment(playerID, GovernmentTypeEnum.Monarchy);
				}
			}

			bool forcePeaceTreatyWithVisitingPlayer = false;

			if (player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Peace) && visitingPlayerWeaker &&
				(player.MilitaryPower < visitingPlayer.MilitaryPower || player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Vendetta)))
			{
				visitingPlayerWeaker = false;
				forcePeaceTreatyWithVisitingPlayer = true;
				playerAttitude = 0;
			}

			int playerWantsTechnologyID = -1;
			int playerOfferTechnologyID = -1;

			while (true)
			{
				playerWantsTechnologyID = -1;
				playerOfferTechnologyID = -1;
				int latestTechnologyGrade = 0;
				int playerTechnologyCount = 0;
				int visitingPlayerTechnologyCount = 0;

				for (int i = 0; i < 72; i++)
				{
					// Instruction address 0x0000:0x066d, size: 5
					if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(visitingPlayerID, (TechnologyAdvanceEnum)i))
					{
						visitingPlayerTechnologyCount++;
					}

					// Instruction address 0x0000:0x0682, size: 5
					if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, (TechnologyAdvanceEnum)i))
					{
						playerTechnologyCount++;
					}

					// Instruction address 0x0000:0x0698, size: 5
					if (!this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(visitingPlayerID, (TechnologyAdvanceEnum)i))
					{
						// Instruction address 0x0000:0x06aa, size: 5
						if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, (TechnologyAdvanceEnum)i))
						{
							playerOfferTechnologyID = i;
						}
					}

					// Instruction address 0x0000:0x06c3, size: 5
					if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(visitingPlayerID, (TechnologyAdvanceEnum)i) &&
						!this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, (TechnologyAdvanceEnum)i) &&
						this.parent.GameEngine.F0_1ade_2317_GradeTechnology(playerID, (TechnologyAdvanceEnum)i) >= latestTechnologyGrade)
					{
						playerWantsTechnologyID = i;
						latestTechnologyGrade = this.parent.GameEngine.F0_1ade_2317_GradeTechnology(playerID, (TechnologyAdvanceEnum)i);
					}
				}

				if ((player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.EverFought) || visitingPlayerWeaker) && playerTechnologyCount > 6) 
					break;

				if (visitingPlayerTechnologyCount < playerTechnologyCount || playerOfferTechnologyID == -1 || F6_0000_16cd_MeetWithEmissary(playerID, x, y) == -1)
					break;

				this.parent.Var_3936 = 1;
				this.Var_d76c = 12;

				// Instruction address 0x0000:0x077b, size: 5
				this.parent.Array_30b8[3] = this.parent.GameData.TechnologyAdvances[playerOfferTechnologyID].Name;

				if (this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*EXCHANGE"), 36, 139) != 1)
					break;

				this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

				this.parent.Var_3936 = -1;
				this.parent.Var_3c62 = 1;

				// Instruction address 0x0000:0x07cf, size: 5
				this.parent.Actions.F0_2459_06f2_AcquireTechnologyFromAnotherPlayer(playerID, parent.GameData.HumanPlayerID);

				this.parent.Var_aa_Screen0_Rectangle.FontID = this.Var_67ec_GovernmentFontID;
				this.parent.Var_3c62 = 1;

				// Instruction address 0x0000:0x07ee, size: 5
				this.parent.Actions.F0_2459_06f2_AcquireTechnologyFromAnotherPlayer(visitingPlayerID, playerID);

				// Instruction address 0x0000:0x07f6, size: 5
				this.parent.CommonTools.StopPaletteCycleSlots();

				this.parent.Var_aa_Screen0_Rectangle.FontID = this.Var_67ec_GovernmentFontID;
				visitingPlayerWeaker = false;
				this.parent.Var_3936 = 1;

				this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
			}

			if (visitingPlayerWeaker || flag || !player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Peace) || visitingPlayerStrengthRating <= 2)
			{
				if ((this.parent.GameData.RuleDebugFlags & RuleDebugFlagEnum.Bit0) == RuleDebugFlagEnum.None)
				{
					visitingPlayerWeaker = true;
					playerAttitude = 0;
					visitingPlayerStrengthRating = 0;
					forcePeaceTreatyWithVisitingPlayer = false;
				}

				if (breakTreatyWithPlayerID != -1 && playerAttitude != 0 && F6_0000_16cd_MeetWithEmissary(playerID, x, y) != -1)
				{
					if (visitingPlayerWeaker)
					{
						this.parent.Var_3936 = 2;
					}
					else
					{
						this.parent.Var_3936 = 1;
					}

					this.Var_d76c = 12;

					if (visitingPlayerWeaker)
					{
						// Instruction address 0x0000:0x08f3, size: 5
						this.parent.CommonTools.PlayTune(33, 0);
					}

					// Instruction address 0x0000:0x08a3, size: 5
					this.parent.Array_30b8[1] = this.parent.GameData.Players[breakTreatyWithPlayerID].Nation;

					if (visitingPlayerWeaker)
					{
						// Instruction address 0x0000:0x08be, size: 5
						this.parent.Array_30b8[3] = "demand";
					}
					else
					{
						// Instruction address 0x0000:0x08be, size: 5
						this.parent.Array_30b8[3] = "request";
					}

					if (this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*CANCEL"), 36, 139) == 1)
					{
						visitingPlayerWeaker = false;

						if (this.parent.GameRNG.Next(2) != 0)
						{
							playerStrength = 0;
						}

						// Instruction address 0x0000:0x0938, size: 5
						this.parent.Diplomacy.F0_2517_0aa1_ClearDiplomacyFlags(visitingPlayerID, breakTreatyWithPlayerID, DiplomacyFlagsEnum.Peace);

						this.parent.GameData.Players[breakTreatyWithPlayerID].Diplomacy[visitingPlayerID] |= DiplomacyFlagsEnum.Vendetta;
					}
				}

				if (playerStrength != 0 && playerAttitude == 2 && visitingPlayer.Coins > playerStrength && F6_0000_16cd_MeetWithEmissary(playerID, x, y) != -1)
				{
					this.Var_6b8e = 0;
					this.parent.Var_3936 = 2;
					this.Var_d76c = 12;

					// Instruction address 0x0000:0x09e8, size: 5
					this.parent.CommonTools.PlayTune(33, 0);

					// Instruction address 0x0000:0x09b9, size: 5
					this.parent.Array_30b8[2] = $"{playerStrength}";

					if (this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*TRIBUTE"), 36, 139) == 1)
					{
						visitingPlayer.Coins -= (short)playerStrength;
						player.Coins += (short)playerStrength;
						visitingPlayerWeaker = false;
					}

					playerStrength = 999;
				}

				if (playerAttitude != 0 && playerWantsTechnologyID != -1 && playerStrength != 999 && F6_0000_16cd_MeetWithEmissary(playerID, x, y) != -1)
				{
					this.Var_6b8e = 0;
					this.parent.Var_3936 = 2;
					this.Var_d76c = 12;

					// Instruction address 0x0000:0x0a94, size: 5
					this.parent.CommonTools.PlayTune(33, 0);

					// Instruction address 0x0000:0x0a6a, size: 5
					this.parent.Array_30b8[3] = this.parent.GameData.TechnologyAdvances[playerWantsTechnologyID].Name;

					if (this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*TAKECIV"), 36, 139) == 1)
					{
						// Instruction address 0x0000:0x0abe, size: 5
						this.parent.GameEngine.F0_1ade_1d2e_ResearchFinished(playerID, visitingPlayerID, (TechnologyAdvanceEnum)playerWantsTechnologyID);

						visitingPlayerWeaker = false;
					}

					playerStrength = 999;
				}

				if (visitingPlayerWeaker && player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Peace) && playerStrength > 50)
				{
					if (F6_0000_16cd_MeetWithEmissary(playerID, x, y) == -1)
					{
						// Instruction address 0x0000:0x0c0e, size: 5
						this.parent.MenuBoxDialog.ShowDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*PROVOKE", 40), 40, 100);
					}
					else
					{
						this.Var_6b8e = 1;
						this.parent.Var_3936 = 2;
						this.Var_d76c = 12;

						// Instruction address 0x0000:0x0b0a, size: 5
						this.parent.CommonTools.PlayTune(33, 0);

						this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*PROVOKE", 40), 36, 139);
					}

					// Instruction address 0x0000:0x0c21, size: 5
					this.parent.Diplomacy.F0_2517_0aa1_ClearDiplomacyFlags(parent.GameData.HumanPlayerID, playerID, DiplomacyFlagsEnum.Peace);
				}
				else if (visitingPlayerWeaker && playerStrength == 999)
				{
					if (F6_0000_16cd_MeetWithEmissary(playerID, x, y) != -1)
					{
						this.Var_6b8e = 1;
						this.parent.Var_3936 = 2;
						this.Var_d76c = 12;

						// Instruction address 0x0000:0x0b86, size: 5
						this.parent.CommonTools.PlayTune(33, 0);

						this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*REJECT", 40), 36, 139);

						// Instruction address 0x0000:0x0c21, size: 5
						this.parent.Diplomacy.F0_2517_0aa1_ClearDiplomacyFlags(parent.GameData.HumanPlayerID, playerID, DiplomacyFlagsEnum.Peace);
					}
				}
				else
				{
					if (visitingPlayerWeaker && (!player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Contact) || flag))
					{
						if (F6_0000_16cd_MeetWithEmissary(playerID, x, y) == -1)
						{
							// Instruction address 0x0000:0x0c0e, size: 5
							this.parent.MenuBoxDialog.ShowDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*RID", 40), 40, 100);

							// Instruction address 0x0000:0x0c21, size: 5
							this.parent.Diplomacy.F0_2517_0aa1_ClearDiplomacyFlags(parent.GameData.HumanPlayerID, playerID, DiplomacyFlagsEnum.Peace);

						}
						else
						{
							this.Var_6b8e = 1;
							this.parent.Var_3936 = 2;
							this.Var_d76c = 12;

							// Instruction address 0x0000:0x0bd2, size: 5
							this.parent.CommonTools.PlayTune(33, 0);

							this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*RID", 40), 36, 139);

							// Instruction address 0x0000:0x0c21, size: 5
							this.parent.Diplomacy.F0_2517_0aa1_ClearDiplomacyFlags(parent.GameData.HumanPlayerID, playerID, DiplomacyFlagsEnum.Peace);
						}
					}
				}

				if (!visitingPlayerWeaker && (!player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Peace) || flag) &&
					F6_0000_16cd_MeetWithEmissary(playerID, x, y) != -1)
				{
					this.Var_6b8e = 0;
					this.parent.Var_3936 = 0;
					this.Var_d76c = 12;

					if (this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*PEACE"), 36, 139) == 1)
					{
						this.Var_d76c = 12;
						this.parent.Array_30b8[3] = player.Nationality;
						this.parent.Array_30b8[0] = visitingPlayer.Nationality;

						this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*TREATY"), 36, 139);

						F6_0000_1a99_DeleteNearbyUnits(playerID);

						player.ContactPlayerCount = (short)(this.parent.GameData.TurnCount + 16);
					}
					else
					{
						if (visitingPlayer.GovernmentType != GovernmentTypeEnum.Anarchy &&
							visitingPlayer.GovernmentType != GovernmentTypeEnum.Despotism &&
							visitingPlayer.GovernmentType != GovernmentTypeEnum.Monarchy &&
							visitingPlayer.GovernmentType != GovernmentTypeEnum.Communist)
						{
							this.parent.MenuBoxDialog.ShowInlineDialog("You are overruled by the Senate.\nTreaty signed.\n", 36, 139);

							F6_0000_1a99_DeleteNearbyUnits(playerID);
						}
						else
						{
							if (player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Peace))
							{
								// Instruction address 0x0000:0x0d22, size: 5
								this.parent.Diplomacy.F0_2517_0aa1_ClearDiplomacyFlags(visitingPlayerID, playerID, DiplomacyFlagsEnum.Peace);
							}

							if (visitingPlayerStrengthRating >= 4 && playerOfferTechnologyID != -1 &&
								(player.Diplomacy[visitingPlayerID] & (DiplomacyFlagsEnum.Peace | DiplomacyFlagsEnum.Vendetta)) == DiplomacyFlagsEnum.None)
							{
								this.parent.Var_3936 = 0;
								this.Var_d76c = 12;

								// Instruction address 0x0000:0x0d61, size: 5
								this.parent.Array_30b8[3] = this.parent.GameData.TechnologyAdvances[playerOfferTechnologyID].Name;

								if (this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*GIVECIV"), 36, 139) == 1)
								{
									this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

									// Instruction address 0x0000:0x0dad, size: 5
									this.parent.CommonTools.StopPaletteCycleSlots();

									this.parent.Var_3936 = -1;
									this.parent.Var_3c62 = 1;

									// Instruction address 0x0000:0x0dc8, size: 5
									this.parent.GameEngine.F0_1ade_1d2e_ResearchFinished(visitingPlayerID, playerID, (TechnologyAdvanceEnum)playerOfferTechnologyID);

									this.parent.Var_aa_Screen0_Rectangle.FontID = this.Var_67ec_GovernmentFontID;

									// Instruction address 0x0000:0x0dda, size: 5
									this.parent.CommonTools.StopPaletteCycleSlots();

									this.parent.Var_3936 = 0;

									this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);

									this.Var_d76c = 12;
									this.parent.Array_30b8[3] = player.Nationality;
									this.parent.Array_30b8[0] = visitingPlayer.Nationality;

									this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*TREATY"), 36, 139);

									F6_0000_1a99_DeleteNearbyUnits(playerID);

									contactPlayerCount = parent.GameData.TurnCount;
								}
							}

							if ((player.Diplomacy[visitingPlayerID] & (DiplomacyFlagsEnum.Peace | DiplomacyFlagsEnum.Vendetta)) == DiplomacyFlagsEnum.None)
							{
								// Instruction address 0x0000:0x0e43, size: 5
								int coinAmount = this.parent.CommonTools.CheckValueRange((visitingPlayerStrengthRating * 2) - 4, 0, player.Coins / 50) * 50;

								if (coinAmount != 0)
								{
									this.parent.Var_3936 = 0;
									this.Var_d76c = 12;

									// Instruction address 0x0000:0x0e87, size: 5
									this.parent.Array_30b8[2] = $"{coinAmount}";

									if (this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*GIVECASH"), 36, 139) == 1)
									{
										this.Var_d76c = 12;
										this.parent.Array_30b8[3] = player.Nationality;
										this.parent.Array_30b8[0] = visitingPlayer.Nationality;

										this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*TREATY"), 36, 139);

										F6_0000_1a99_DeleteNearbyUnits(playerID);

										visitingPlayer.Coins += (short)coinAmount;
										player.Coins -= (short)coinAmount;

										contactPlayerCount = parent.GameData.TurnCount;
									}
								}
							}

							if (visitingPlayerStrengthRating != 0 && player.CityCount <= 1 &&
								(this.parent.GameData.Players[(ushort)playerID].Diplomacy[visitingPlayerID] & (DiplomacyFlagsEnum.Peace | DiplomacyFlagsEnum.Vendetta)) == DiplomacyFlagsEnum.None)
							{
								this.parent.Var_3936 = 0;
								this.Var_d76c = 12;

								// Instruction address 0x0000:0x0f4a, size: 5
								this.parent.Array_30b8[2] = $"{player.Coins}";

								if (this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*GROVEL"), 36, 139) == 1)
								{
									this.Var_d76c = 12;
									this.parent.Array_30b8[3] = player.Nationality;
									this.parent.Array_30b8[0] = visitingPlayer.Nationality;

									this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*TREATY"), 36, 139);

									F6_0000_1a99_DeleteNearbyUnits(playerID);

									visitingPlayer.Coins += player.Coins;
									player.Coins = 0;

									this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

									// Instruction address 0x0000:0x0fc1, size: 5
									this.parent.CommonTools.StopPaletteCycleSlots();

									this.parent.Var_3936 = -1;

									for (int i = 0; i < 72; i++)
									{
										if (!this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(visitingPlayerID, (TechnologyAdvanceEnum)i) &&
											this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, (TechnologyAdvanceEnum)i))
										{
											this.parent.Var_3c62 = 1;

											// Instruction address 0x0000:0x1006, size: 5
											this.parent.GameEngine.F0_1ade_1d2e_ResearchFinished(visitingPlayerID, playerID, (TechnologyAdvanceEnum)i);
										}
									}

									this.parent.Var_aa_Screen0_Rectangle.FontID = this.Var_67ec_GovernmentFontID;

									// Instruction address 0x0000:0x1021, size: 5
									this.parent.CommonTools.StopPaletteCycleSlots();

									this.parent.Var_3936 = 0;

									this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);

									contactPlayerCount = parent.GameData.TurnCount;
								}
							}

							if (!player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Peace))
							{
								this.Var_6b8e = 1;
								this.parent.Var_3936 = 2;
								this.Var_d76c = 4;

								// Instruction address 0x0000:0x1059, size: 5
								this.parent.CommonTools.PlayTune(33, 0);

								this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*MOBILIZE"), 36, 139);
							}
						}
					}
				}

				if (player.NationalityID == 14)
				{
					// !!! Need to implement leader pronouns for this to work!
				}

				this.Var_6b8e = 0;

				if (!visitingPlayerWeaker && player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Peace) && F6_0000_16cd_MeetWithEmissary(playerID, x, y) != -1)
				{
					if (playerAttitude != 0 && playerStrength != 999)
					{
						this.parent.Var_3936 = 1;
						this.Var_d76c = 4;

						this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*ATTITUDE"), 36, 139);
					}
					else
					{
						this.parent.Var_3936 = 0;
						this.Var_d76c = 12;

						this.parent.MenuBoxDialog.ShowInlineDialog($"We welcome the friendship of the\n{visitingPlayer.Nationality}" +
							" people and their most\nwise and munificent leader:\n" +
							$"{this.parent.Array_19b2_GovernmentTypeNames[(int)visitingPlayer.GovernmentType]} " +
							$"{visitingPlayer.Name}.\n", 36, 139);
					}
				}
			
				this.Var_6b8e = 1;

				if (player.Diplomacy[visitingPlayerID].HasFlag(DiplomacyFlagsEnum.Peace) && F6_0000_16cd_MeetWithEmissary(playerID, x, y) != -1)
				{
					while (true)
					{
						if (this.parent.GameData.TurnCount - contactPlayerCount < 16 ||
							(visitingPlayer.GovernmentType != GovernmentTypeEnum.Anarchy &&
								visitingPlayer.GovernmentType != GovernmentTypeEnum.Despotism &&
								visitingPlayer.GovernmentType != GovernmentTypeEnum.Monarchy &&
								visitingPlayer.GovernmentType != GovernmentTypeEnum.Communist))
						{
							this.parent.Var_b276_MenuBoxDisabledOptions = 0x4;
						}

						if (this.parent.GameData.ActiveCivilizations == ((0x1 << playerID) | (0x1 << visitingPlayerID)))
						{
							this.parent.Var_b276_MenuBoxDisabledOptions |= 0x2;
						}

						// Instruction address 0x0000:0x1216, size: 5
						this.parent.Array_30b8[3] = player.Nation;

						int respondMenuSelection = this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*THREAT"), 36, 139);

						if (respondMenuSelection == 2)
						{
							// Instruction address 0x0000:0x129f, size: 5
							int coinAmount = this.parent.CommonTools.CheckValueRange(visitingPlayerStrengthRating, 0, player.Coins / 50) * 50;

							if (coinAmount != 0)
							{
								this.parent.Var_3936 = 0;
								this.Var_d76c = 12;

								// Instruction address 0x0000:0x12e0, size: 5
								this.parent.Array_30b8[2] = $"{coinAmount}";

								this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*GIVEMORE"), 36, 139);

								visitingPlayer.Coins += (short)coinAmount;
								player.Coins -= (short)coinAmount;
								player.ContactPlayerCount = this.parent.GameData.TurnCount;
							}
							else
							{
								if (visitingPlayerWeakerOldValue)
								{
									// Instruction address 0x0000:0x133c, size: 5
									this.parent.CommonTools.PlayTune(33, 0);

									this.parent.Var_3936 = 2;
									this.Var_d76c = 12;

									this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*PROVOKE"), 36, 139);

									// Instruction address 0x0000:0x1360, size: 5
									this.parent.Diplomacy.F0_2517_0aa1_ClearDiplomacyFlags(visitingPlayerID, playerID, DiplomacyFlagsEnum.Peace);
								}
								else
								{
									this.parent.Var_3936 = 1;
									this.Var_d76c = 4;

									this.parent.MenuBoxDialog.ShowInlineDialog("We ignore your feeble threats.\n", 36, 139);
								}
							}
						}

						if (respondMenuSelection == 1)
						{
							List<int> attackPlayers = new();
							List<string> attackNations = new();

							for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
							{
								if (i != visitingPlayerID && i != playerID && (this.parent.GameData.ActiveCivilizations & (0x1 << i)) != 0)
								{
									attackPlayers.Add(i);

									// Instruction address 0x0000:0x13e5, size: 5
									attackNations.Add(this.parent.GameData.Players[i].Nation);
								}
							}

							int attackMenuSelection = this.parent.MenuBoxDialog.ShowInlineChoice("You must attack the evil:", attackNations, 36, 139);
							this.parent.Var_3936 = 1;

							if (attackMenuSelection >= 0 && attackMenuSelection < attackPlayers.Count)
							{
								int attackPlayerID = attackPlayers[attackMenuSelection];

								// Instruction address 0x0000:0x1460, size: 5
								this.parent.Array_30b8[3] = this.parent.GameData.Players[attackPlayerID].Nation;

								this.Var_d76c = 4;

								if (!player.Diplomacy[attackPlayerID].HasFlag(DiplomacyFlagsEnum.Contact))
								{
									this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*NOCONTACT"), 36, 139);

									break;
								}

								if (player.Diplomacy[attackPlayerID].HasFlag(DiplomacyFlagsEnum.Peace))
								{
									// Instruction address 0x0000:0x14f1, size: 5
									int giveCoins = this.parent.CommonTools.CheckValueRange(((this.parent.GameData.Players[attackPlayerID].MilitaryPower / 2) * (player.Coins / 100)) / 50, 2, 9999) * 50;

									// Instruction address 0x0000:0x152e, size: 5
									this.parent.Array_30b8[2] = $"{giveCoins}";

									if (this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*MERCENARY"), 36, 139) == 1)
									{
										if (visitingPlayer.Coins >= giveCoins)
										{
											// !!! Paying other player for declaring a war doesn't really make him to declare a war?
											player.Coins += (short)giveCoins;
											visitingPlayer.Coins -= (short)giveCoins;

											this.parent.MenuBoxDialog.ShowInlineDialog(
												$"{player.Nation} declare war\non the {this.parent.GameData.Players[attackPlayerID].Nation}.\n", 36, 139);
										}
										else
										{
											this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*UNFORTUNATE"), 36, 139);
										}
									}
								}
								else
								{
									this.parent.MenuBoxDialog.ShowInlineDialog(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*ATWAR"), 36, 139);
									continue;
								}
							}
						}

						break;
					}
				}

				if (forcePeaceTreatyWithVisitingPlayer)
				{
					player.Diplomacy[visitingPlayerID] |= DiplomacyFlagsEnum.PeaceTreaty;
				}
			
				player.Diplomacy[visitingPlayerID] |= DiplomacyFlagsEnum.EverFought;
				player.Diplomacy[visitingPlayerID] ^= DiplomacyFlagsEnum.EverFought;
				visitingPlayer.Diplomacy[playerID] |= DiplomacyFlagsEnum.EverFought;
				visitingPlayer.Diplomacy[playerID] ^= DiplomacyFlagsEnum.EverFought;

				if (this.parent.Var_3934 != -1 && player.CityCount > 4 && (visitingPlayer.Ranking + 1) < player.Ranking && !visitingPlayer.Diplomacy[playerID].HasFlag(DiplomacyFlagsEnum.Peace))
				{
					// Instruction address 0x0000:0x1649, size: 5
					this.parent.Array_30b8[1] = player.Nation;

					this.parent.Help.F4_0000_02d3_ShowInstantAdvicePopup("*SCHISM");
				}
			}

			if (this.parent.Var_3934 != -1)
			{
				F6_0000_16ac_RestoreGameScreen();
			}
		
			if (player.NationalityID == 14)
			{
				// !!! Need to implement leader pronouns for this to work!
			}

			this.parent.Var_d804 = 0;
			this.parent.Var_3934 = -1;
			this.parent.Var_3936 = -1;
		}

		/// <summary>
		/// Restore game screen
		/// </summary>
		public void F6_0000_16ac_RestoreGameScreen()
		{
			//this.oCPU.Log.EnterBlock("F6_0000_16ac()");

			// function body
			if (!this.parent.BotsOnly)
				F6_0000_233c_FreeGovernmentResources();

			this.parent.Var_aa_Screen0_Rectangle.FontID = 1;

			// Instruction address 0x0000:0x16b9, size: 5
			this.parent.GameEngine.F0_1238_1b44_RedrawMapWithBlankingEffect();

			this.parent.Var_3936 = -1;
			this.parent.Var_3934 = 0;
			this.parent.Var_d804 = 0;
		}

		/// <summary>
		/// An emissary of another leader comes between the turns. In the original these visits never happened: Var_3934 is -1
		/// outside of a meeting, which also means that the visitor was refused.
		/// </summary>
		/// <param name="playerID"></param>
		/// <returns>Whether the human receives the emissary. If so, EndEmissaryVisit must follow.</returns>
		public bool ReceiveEmissary(int playerID)
		{
			// not while the human talks to a leader, and not in the games that bots play
			if (this.parent.BotsOnly || this.parent.Var_3934 != -1)
				return false;

			this.parent.Var_d804 = 0;
			this.parent.Var_3934 = 0;

			if (F6_0000_16cd_MeetWithEmissary(playerID, -1, 0) != -1)
				return true;

			this.parent.Var_d804 = 0;

			return false;
		}

		/// <summary>
		/// The emissary leaves: back to the map, and no meeting any more
		/// </summary>
		public void EndEmissaryVisit()
		{
			F6_0000_16ac_RestoreGameScreen();

			this.parent.Var_3934 = -1;
		}

		/// <summary>
		/// Meet with emissary from another player and show greeting message
		/// </summary>
		/// <param name="playerID"></param>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns></returns>
		public int F6_0000_16cd_MeetWithEmissary(int playerID, int x, int y)
		{
			if (this.parent.BotsOnly && this.parent.Seat == null)
				return -1;

			if (this.parent.Seat != null)
			{
				if (this.parent.Var_d804 == 0)
				{
					this.parent.Var_d804 = 1;

					// (a talk the bot asked for itself has begun already)
					if (!this.parent.Seat.MeetLeader(playerID, this.parent.Var_3934 == 0))
						this.parent.Var_3934 = -1;
				}

				return this.parent.Var_3934;
			}

			//this.CPU.Log.EnterBlock($"F6_0000_16cd({playerID}, {x}, {y})");

			// function body			
			if (this.parent.Var_d804 != 0)
			{
				return this.parent.Var_3934;
			}

			this.parent.Var_d804 = 1;

			if (this.parent.Var_3934 == 0)
			{
				if (x != -1)
				{
					// Instruction address 0x0000:0x1705, size: 5
					this.parent.MapManagement.F0_2aea_0008_DrawVisibleMap(parent.GameData.HumanPlayerID, x - 8, y - 2);
				}

				while (true)
				{
					// Instruction address 0x0000:0x1787, size: 5
					this.parent.CommonTools.PlayTune(this.parent.GameData.Nations[this.parent.GameData.Players[playerID].NationalityID].ShortTune, 3);

					// Instruction address 0x0000:0x17a0, size: 5
					this.parent.Var_3934 = -this.parent.MenuBoxDialog.ShowDialog($"An emissary from the\n{this.parent.GameData.Players[playerID].Nation}" +
						" wishes to\nspeak with you.\nWill you receive him?\n Yes.\n No.\n" +
						$"{(this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Diplomacy[playerID].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished) ? " Check Intelligence\n" : "")}", 100, 80);

					if (this.parent.Var_3934 != -2)
					{
						break;
					}

					this.parent.Reports.F14_0000_1164_IntelligenceReport(playerID);
				}
			}

			if (this.parent.Var_3934 != -1)
			{
				F6_0000_1d2b_LoadGovernmentResources(playerID);

				// Instruction address 0x0000:0x1802, size: 5
				this.parent.CommonTools.PlayTune(this.parent.GameData.Nations[this.parent.GameData.Players[playerID].NationalityID].LongTune, 3);

				this.Var_67ec_GovernmentFontID = this.parent.Array_36fa_0_LeaderFontID[this.parent.GameData.Players[playerID].NationalityID & 0xf] + 8;

				if (this.Var_67ec_GovernmentFontID == 10)
				{
					this.Var_67ec_GovernmentFontID = 3;
				}

				this.parent.Var_aa_Screen0_Rectangle.FontID = this.Var_67ec_GovernmentFontID;
				this.parent.Var_3936 = 1;
				this.Var_67e8 = -1;
				this.Var_7ef4 = 0;
				this.Var_d76c = 12;

				StringBuilder greetingText = new();

				if (this.parent.GameData.Players[playerID].Diplomacy[this.parent.GameData.HumanPlayerID].HasFlag(DiplomacyFlagsEnum.Vendetta))
				{
					// Instruction address 0x0000:0x189c, size: 5
					greetingText.Append("O most untrustworthy leader of the\ninfidels, hear now ");
				}
				else
				{
					// Instruction address 0x0000:0x189c, size: 5
					greetingText.Append("Greetings from ");
				}

				// Instruction address 0x0000:0x18a8, size: 5
				switch (this.parent.GameRNG.Next(4))
				{
					case 0:
						// Instruction address 0x0000:0x18d4, size: 5
						greetingText.Append($"the most exalted\n{this.parent.Array_19b2_GovernmentTypeNames[(int)this.parent.GameData.Players[playerID].GovernmentType]}: ");
						greetingText.Append($"{this.parent.GameData.Players[playerID].Name} ");
						break;

					case 1:
						// Instruction address 0x0000:0x1937, size: 5
						greetingText.Append($"{this.parent.GameData.Players[playerID].Name}, ruler\nand ");
						greetingText.Append($"{this.parent.Array_19b2_GovernmentTypeNames[(int)this.parent.GameData.Players[playerID].GovernmentType]} ");
						break;

					case 2:
						// Instruction address 0x0000:0x1972, size: 5
						greetingText.Append($"our most wise\n{this.parent.Array_19b2_GovernmentTypeNames[(int)this.parent.GameData.Players[playerID].GovernmentType]}: ");
						greetingText.Append($"{this.parent.GameData.Players[playerID].Name} ");
						break;

					case 3:
						// Instruction address 0x0000:0x19c3, size: 5
						greetingText.Append($"he who makes mortals\ntremble: {this.parent.GameData.Players[playerID].Name} ");
						break;
				}

				// Instruction address 0x0000:0x19ee, size: 5
				string nationText = $"of the {this.parent.GameData.Players[playerID].Nation}...";
				string text = greetingText.ToString();
				string lastLine = text.Substring(text.LastIndexOf('\n') + 1);

				// A long title, name and nation together ran over the right side of the panel: there the nation goes to the next line
				if (this.parent.Graphics.GetDrawStringSize(this.parent.Var_aa_Screen0_Rectangle.FontID, lastLine + nationText).Width > 250)
				{
					greetingText.Length--;
					greetingText.Append('\n');
				}

				greetingText.Append($"{nationText}\n");

				if (this.parent.GameData.Players[playerID].ActiveUnits[(int)UnitTypeEnum.Nuclear] != 0)
				{
					// Instruction address 0x0000:0x1a32, size: 5
					greetingText.Append("Our words are backed\nwith NUCLEAR WEAPONS!\n");
				}

				this.parent.MenuBoxDialog.ShowInlineDialog(greetingText.ToString(), 36, 139);
			}

			return this.parent.Var_3934;
		}

		/// <summary>
		/// Delete units from player if the human player city is near, but only for easy difficulty
		/// </summary>
		/// <param name="playerID"></param>
		private void F6_0000_1a99_DeleteNearbyUnits(int playerID)
		{
			//this.CPU.Log.EnterBlock($"F6_0000_1a99({playerID})");

			// function body
			// Instruction address 0x0000:0x1aab, size: 5
			this.parent.Diplomacy.F0_2517_0a30_SetDiplomacyFlags(this.parent.GameData.HumanPlayerID, playerID, DiplomacyFlagsEnum.Peace);

			this.parent.GameData.Players[playerID].ContactPlayerCount = (short)(this.parent.GameData.TurnCount + 16);

			if (this.parent.GameData.DifficultyLevel == 0)
			{
				for (int i = 0; i < 128; i++)
				{
					if (this.parent.GameData.Players[playerID].Units[i].UnitType != UnitTypeEnum.None)
					{
						// Instruction address 0x0000:0x1af1, size: 5
						int nearestCityID = this.parent.MapManagement.FindNearestCity(this.parent.GameData.Players[playerID].Units[i].Position.X,
							this.parent.GameData.Players[playerID].Units[i].Position.Y);

						if (nearestCityID >= 0 && this.parent.GameData.Cities[nearestCityID].PlayerID == this.parent.GameData.HumanPlayerID &&
							this.parent.MapManagement.GetDistance(this.parent.GameData.Players[playerID].Units[i].Position, this.parent.GameData.Cities[nearestCityID].Position) < 3)
						{
							// Instruction address 0x0000:0x1b1c, size: 5
							this.parent.UnitManagement.F0_1866_0f10_DeleteUnit(playerID, i);
						}
					}
				}
			}
		}

		/// <summary>
		/// ?
		/// </summary>
		public void F6_0000_1b33()
		{
			//this.CPU.Log.EnterBlock("F6_0000_1b33()");

			// function body
			int local_2;
			int local_4;

			this.Var_7ef4 = -1;

			if (this.Var_d76c == 0 || this.Var_67f4 != 0)
			{
				if (this.Array_3ab8[this.Var_67f4] != 0)
				{
					if (this.Array_3ab8[this.Var_67f4] > 0)
					{
						this.Var_67f4++;
					}
					else
					{
						switch (this.Array_3ab8[this.Var_67f4])
						{
							case -1:
								this.Var_67f4 = 0;
								break;

							case -2:
								this.Var_67f4 = 6;
								break;

							case -3:
								this.Var_67f4 = 14;
								break;
						}
					}
				}
				else
				{
					int local_6 = -1;

					switch (this.parent.Var_3936)
					{
						case 0:
							this.Array_3a94[6] = (this.Var_6b8e != 0) ? 4 : 2;

							if (this.Var_67f4 != 6)
							{
								local_6 = 3;
							}
							break;

						case 1:
							if (this.Var_67f4 != 0)
							{
								local_6 = 0;
							}
							break;

						case 2:
							this.Array_3aa6[14] = (this.Var_6b8e != 0) ? 11 : 7;
							this.Array_3aa6[17] = (this.Var_6b8e != 0) ? 11 : 7;

							if (this.Var_67f4 != 14)
							{
								local_6 = 12;
							}
							break;
					}

					if (this.Var_d76c != 0 && this.Var_67f4 != 0)
					{
						local_6 = 0;
					}

					if (local_6 != -1)
					{
						if (this.Var_67f4 == 0)
						{
							this.Var_67f4 = local_6;
						}

						if (this.Var_67f4 == 6 || this.Var_67f4 == 14)
						{
							this.Var_67f4++;
						}
					}
					else
					{
						this.Var_7ef4 = 0;

						if (this.Var_67f4 == 14)
						{
							this.Var_7ef4 = 1;
						}

						if (this.Var_67f4 == 6)
						{
							this.Var_7ef4 = 2;
						}
					}
				}

				if (this.Var_67f6 == 0 && this.parent.AnimationRNG.Next(12) == 0 && this.Array_3ab8[this.Var_67f4] == 0)
				{
					if (this.Var_67f4 == 0)
					{
						this.Var_67f4 = 1;
					}
					else if (this.Var_67f4 == 6)
					{
						this.Var_67f4 = 10;
					}
					else if (this.Var_67f4 == 14)
					{
						this.Var_67f4 = 17;
					}
				}

				local_4 = this.Array_3a94[this.Var_67f4];
				local_2 = this.Array_3aa6[this.Var_67f4];
			}
			else
			{
				if (this.Var_67f4 != 0)
				{
					local_4 = 5;
				}
				else
				{
					local_4 = -1;
				}

				if (this.parent.AnimationRNG.Next(2) != 0)
				{
					local_2 = 9;
				}
				else
				{
					local_2 = 0;
				}

				if ((this.Var_d76c & 0x3) == 0)
				{
					local_2 = 8;
				}

				this.Var_d76c--;
				this.Var_67f6 = 4;
			}

			if (this.Var_67f6 > 0)
			{
				this.Var_67f6--;
			}

			F6_0000_2362(local_4, local_2, this.Var_7ef4);

			// Instruction address 0x0000:0x1d22, size: 5
			this.parent.CommonTools.WaitTimer(10);
		}

		/// <summary>
		/// The picture with the people who stand behind the leader: the government's, or a replacement with people of the leader's own land
		/// (PEOPLE and a letter for the land, then A or M). Those have no moving heads
		/// </summary>
		private string GetAttendantsFileName(int playerID)
		{
			GovernmentTypeEnum government = this.parent.GameData.Players[playerID].GovernmentType;
			bool isCommunist = government == GovernmentTypeEnum.Communist;
			int leader = this.parent.Array_3938_NationalityIDToLeaderID[this.parent.GameData.Players[playerID].NationalityID];

			// as the rooms: new after Invention, but a king's are old ones also later on, and a communist's are new
			bool isKing = (int)government / 2 == 1;
			bool hasNewPeople = isCommunist || (this.Var_67ee_PlayerHasInvention && !isKing);

			// by the number of the leader's picture
			char land = leader switch
			{
				0 => 'B', // English
				1 => 'E', // Egyptians
				2 => 'I', // Indians
				3 => 'Z', // Zulus
				4 => 'U', // Americans
				5 => 'M', // Mongols
				6 => 'C', // Chinese
				7 => hasNewPeople ? 'E' : 'S', // Babylonians
				8 => 'R', // Russians
				9 => 'A', // Aztecs
				10 => hasNewPeople ? 'L' : 'G', // Romans
				11 => 'F', // French
				12 => 'D', // Germans
				_ => hasNewPeople ? 'H' : 'G' // Greeks
			};
			string people = $"PEOPLE{land}{(hasNewPeople ? 'M' : 'A')}.PIC";

			// the government's pictures show a European court after Invention and a communist's staff: those stay where they fit
			bool isEuropean = leader is 0 or 4 or 8 or >= 10;
			bool fitsGovernment = isEuropean && (isCommunist || (isKing && this.Var_67ee_PlayerHasInvention));

			if (!fitsGovernment && CustomAssets.HasReplacement(people) && CustomAssets.HasReplacement("GOVT0A.PIC"))
				return people;

			return $"GOVT{(isCommunist ? 3 : (int)government / 2)}" +
				$"{((this.Var_67ee_PlayerHasInvention && !isCommunist) ? 'M' : 'A')}.PIC";
		}

		/// <summary>
		/// Loads government resources
		/// </summary>
		/// <param name="playerID"></param>
		private void F6_0000_1d2b_LoadGovernmentResources(int playerID)
		{
			//this.CPU.Log.EnterBlock($"F6_0000_1d2b({playerID})");

			// function body
			this.Var_67f2 = playerID;

			// Instruction address 0x0000:0x1e6f, size: 5
			this.Var_67ee_PlayerHasInvention = this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(playerID, TechnologyAdvanceEnum.Invention);

			// Instruction address 0x0000:0x1e98, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, GetAttendantsFileName(playerID), false);

			for (int i = 0; i < 4; i++)
			{
				// Instruction address 0x0000:0x1ebd, size: 5
				this.Array_804e[i, 0] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, (i * 80) + 1, 101, 78, 99);
			}

			this.Var_67f8_LeaderID = this.parent.Array_3938_NationalityIDToLeaderID[this.parent.GameData.Players[playerID].NationalityID];

			// Instruction address 0x0000:0x1f4e, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, $"KING{this.Var_67f8_LeaderID:d2}.PIC", false);

			// Instruction address 0x0000:0x1f6a, size: 5
			this.Var_b1e6 = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, 181, 67, 139, 133);

			F6_0000_21ac_LoadGovernmentBackground(playerID);

			// Instruction address 0x0000:0x1f8c, size: 5
			for (int i = 0; i < 4; i++)
			{
				for (int j = 0; j < 3; j++)
				{
					if (this.Array_804e[i, j] != -1)
					{
						this.parent.Graphics.FreeResource(this.Array_804e[i, j], "LoadGovernmentResources");
						this.Array_804e[i, j] = -1;
					}
				}
			}

			// Instruction address 0x0000:0x1fa1, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, $"KING{this.Var_67f8_LeaderID:d2}.PIC", false);

			for (int i = 0, j = 0; i < 14; j++, i++)
			{
				if (i == 8 || i == 11)
				{
					j += 2;
				}

				this.Array_7efe[i, 0] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, (j % 5) * 60 + 1, (j / 5) * 50 + 1, 59, 20);
				this.Array_7efe[i, 1] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, (j % 5) * 60 + 1, (j / 5) * 50 + 21, 59, 29);
			}

			// Instruction address 0x0000:0x2057, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			// Instruction address 0x0000:0x20b9, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, GetAttendantsFileName(playerID), false);

			for (int i = 0; i < 4; i++)
			{
				for (int j = 0; j < 3; j++)
				{
					// Instruction address 0x0000:0x20ef, size: 5
					this.Array_804e[i, j] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, (j * 29) + 161, (i * 25) + 1, 28, 24);
				}
			}

			this.Var_67fa = true;

			// Instruction address 0x0000:0x213f, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			// Instruction address 0x0000:0x2170, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);

			this.Var_67ea_ResourcesLoaded = true;
		}

		/// <summary>
		/// Loads government background and palette
		/// </summary>
		/// <param name="playerID"></param>
		private void F6_0000_21ac_LoadGovernmentBackground(int playerID)
		{
			//this.CPU.Log.EnterBlock($"F6_0000_21ac({playerID})");

			// function body
			// Instruction address 0x0000:0x2205, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "BACK" +
				$"{(this.parent.GameData.Players[playerID].GovernmentType != GovernmentTypeEnum.Communist ? (char)('0' + ((int)this.parent.GameData.Players[playerID].GovernmentType / 2)) : '3')}" +
				$"{(this.Var_67ee_PlayerHasInvention && this.parent.GameData.Players[playerID].GovernmentType != GovernmentTypeEnum.Communist ? "M" : "A")}.PIC", false);

			for (int i = 0; i < (this.parent.GameData.RankingOutOf7(playerID) + 1) / 2; i++)
			{
				// Instruction address 0x0000:0x2239, size: 5
				this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_19d4_Screen1_Rectangle,
					this.Array_3afe[i], 34, this.Array_804e[(i + playerID) & 0x3, 0]);
			}

			// Instruction address 0x0000:0x2267, size: 5
			this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_19d4_Screen1_Rectangle, 90, 0, this.Var_b1e6);

			this.Var_67f4 = 0;

			byte[] palette; // 0xc1d6
			byte[] palette1; // 0xbdee

			// Instruction address 0x0000:0x22b2, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0, $"KING{this.Var_67f8_LeaderID:d2}.PAL", out palette);

			// Instruction address 0x0000:0x22c2, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0, "BACK" +
				$"{(this.parent.GameData.Players[playerID].GovernmentType != GovernmentTypeEnum.Communist ? (char)('0' + ((int)this.parent.GameData.Players[playerID].GovernmentType / 2)) : '3')}" +
				$"{(this.Var_67ee_PlayerHasInvention && this.parent.GameData.Players[playerID].GovernmentType != GovernmentTypeEnum.Communist ? "M" : "A")}.PAL", out palette1);

			for (int i = 192; i < 432; i++) // 192 / 3 = 64; 432 / 3 = 144; 144 - 64 = 80; 432 - 192 = 240 / 3 = 80
			{
				//this.oCPU.WriteUInt8(this.oCPU.DS.UInt16, (ushort)(0xbdf4 + i), this.oCPU.ReadUInt8(this.oCPU.DS.UInt16, (ushort)(0xc1dc + i)));

				palette1[i + 6] = palette[i + 6];
			}

			// Instruction address 0x0000:0x22e6, size: 5
			this.parent.CommonTools.StopPaletteCycleSlots();

			// Instruction address 0x0000:0x22fe, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);

			// Instruction address 0x0000:0x230a, size: 5
			this.parent.Graphics.F0_VGA_0162_SetColorsFromColorStruct(palette1);

			// Instruction address 0x0000:0x232a, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}

		/// <summary>
		/// Frees government resources
		/// </summary>
		private void F6_0000_233c_FreeGovernmentResources()
		{
			//this.CPU.Log.EnterBlock("F6_0000_233c()");

			// function body
			// Instruction address 0x0000:0x2340, size: 5
			this.parent.CommonTools.PlayTune(1, 0);

			if (this.Var_67ea_ResourcesLoaded)
			{
				// Instruction address 0x0000:0x2353, size: 5
				for (int i = 0; i < 14; i++)
				{
					for (int j = 0; j < 2; j++)
					{
						if (this.Array_7efe[i, j] != -1)
						{
							this.parent.Graphics.FreeResource(this.Array_7efe[i, j], "FreeGovernmentResources");
							this.Array_7efe[i, j] = -1;
						}
					}
				}

				if (this.Var_b1e6 != -1)
				{
					this.parent.Graphics.FreeResource(this.Var_b1e6, "FreeGovernmentResources");
					this.Var_b1e6 = -1;
				}

				for (int i = 0; i < 4; i++)
				{
					for (int j = 0; j < 3; j++)
					{
						if (this.Array_804e[i, j] != -1)
						{
							this.parent.Graphics.FreeResource(this.Array_804e[i, j], "FreeGovernmentResources");
							this.Array_804e[i, j] = -1;
						}
					}
				}

				this.Var_67ea_ResourcesLoaded = false;
			}
		}

		/// <summary>
		/// ?
		/// </summary>
		/// <param name="param1"></param>
		/// <param name="param2"></param>
		/// <param name="param3"></param>
		private void F6_0000_2362(int param1, int param2, int param3)
		{
			//this.CPU.Log.EnterBlock($"F6_0000_2362({param1}, {param2}, {param3})");

			// function body
			int local_a = ((int)this.parent.GameData.Players[this.Var_67f2].GovernmentType / 2) % 3; // Range 0 to 5 / 2 = 0 to 2

			if (this.parent.GameData.Players[this.Var_67f2].GovernmentType == GovernmentTypeEnum.Communist)
			{
				local_a = 6;
			}
			else
			{
				if (this.Var_67ee_PlayerHasInvention)
				{
					local_a += 3;
				}
			}

			// local_a (0 to 6) can be: 0 to 2, or 3 to 5, or 6

			int x;
			int y;

			if (param3 != -1 && param3 != this.Var_67e8 && this.Var_67fa)
			{
				// Ranking is in range 1 to 7
				for (int i = 0; i < (this.parent.GameData.RankingOutOf7(this.Var_67f2) + 1) / 2; i++)
				{
					int local_c = (i + this.Var_67f2) & 0x3; // 0 to 2
					x = this.Array_3afe[i];
					y = 0;

					x += this.parent.Array_36fa_80_f0[local_a, local_c].X - (local_c * 80);
					x -= this.parent.Array_36fa_82_f2[local_a, local_c].X - 160;

					y += this.parent.Array_36fa_80_f0[local_a, local_c].Y - 100;
					y -= this.parent.Array_36fa_82_f2[local_a, local_c].Y - (local_c * 25);

					// Instruction address 0x0000:0x245c, size: 5
					this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, x, y + 34, this.Array_804e[local_c, param3]);

					this.Var_67e8 = param3;
				}
			}

			(GPoint eyes, GPoint mouth) = FacePlaces(this.Var_67f8_LeaderID);

			if (param1 != -1)
			{
				// Instruction address 0x0000:0x24e3, size: 5
				this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, eyes.X, eyes.Y, this.Array_7efe[param1, 0]);
			}

			if (param2 != -1)
			{
				// Instruction address 0x0000:0x250a, size: 5
				this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, mouth.X, mouth.Y, this.Array_7efe[param2, 1]);
			}
		}

		// the replacement pictures of the leaders: how far the moving face is from the left of the leader, and its eyes and mouth from the top
		private static readonly (int X, int Eyes, int Mouth)[] replacementFaces =
		{
			(40, 38, 63), (40, 34, 63), (40, 37, 64), (40, 48, 70), (40, 34, 62),
			(40, 37, 63), (41, 30, 62), (40, 35, 58), (40, 35, 62), (40, 48, 74),
			(40, 32, 59), (40, 44, 68), (40, 37, 65), (40, 33, 59)
		};

		/// <summary>
		/// The places on the screen for the moving eyes (20 pixels high) and mouth (29) of a leader
		/// </summary>
		public (GPoint Eyes, GPoint Mouth) FacePlaces(int leaderID)
		{
			if (CustomAssets.HasReplacement($"KING{leaderID:d2}.PIC"))
			{
				(int left, int eyes, int mouth) = replacementFaces[leaderID];

				return (new GPoint(90 + left, eyes), new GPoint(90 + left, mouth));
			}

			GPoint face = this.parent.Array_36fa_10_48[leaderID];
			GPoint inPicture = this.parent.Array_36fa_12_4a[leaderID];

			int x = 90 + face.X - 180 - inPicture.X;
			int y = face.Y - 64 - inPicture.Y;

			return (new GPoint(x, y - 2), new GPoint(x, y + 18));
		}

		/// <summary>
		/// For tests: OPENCIV1_TEST_MEET="nationality[,mood 0 pleased | 1 neutral | 2 angry[,variant 0 | 1[,*TOPIC[,government[,invention
		/// 0 | 1[,ranking]]]]]]" opens a meeting with that nation's leader at the human player's first turn, saying the KING.TXT topic if one is
		/// given (an empty topic: a test question), with the leader's civilization under that government (a GovernmentTypeEnum
		/// number) and knowing Invention or not, which choose the picture behind the leader, and with that ranking (1 to 7: 1 to 4 attendants) (several meetings separated by '|').
		/// Without the variable nothing happens.
		/// </summary>
		public void TestMeeting()
		{
			string? value = Environment.GetEnvironmentVariable("OPENCIV1_TEST_MEET");

			if (this.testMeetingDone || string.IsNullOrEmpty(value))
				return;

			this.testMeetingDone = true;

			// several meetings, one after another: "4,0,1,*PEACE|5,2,1,*TRIBUTE"
			string[] meetings = value.Split('|', StringSplitOptions.RemoveEmptyEntries);

			for (int meetingIndex = 0; meetingIndex < meetings.Length; meetingIndex++)
			{
				string meeting = meetings[meetingIndex];
				string[] parts = meeting.Split(',');
				System.Globalization.CultureInfo invariant = System.Globalization.CultureInfo.InvariantCulture;
				int nationalityID = int.Parse(parts[0], invariant);
				int mood = parts.Length > 1 ? int.Parse(parts[1], invariant) : 0;
				int variant = parts.Length > 2 ? int.Parse(parts[2], invariant) : 1;
				int playerID = nationalityID & 7;

				if (playerID == 0 || playerID == this.parent.GameData.HumanPlayerID)
					continue;

				this.parent.GameData.Players[playerID].NationalityID = (short)nationalityID;
				this.parent.GameData.Players[playerID].Name = this.parent.GameData.Nations[nationalityID].Leader;
				this.parent.GameData.Players[playerID].Nation = this.parent.GameData.Nations[nationalityID].Nation;
				this.parent.GameData.Players[playerID].Nationality = this.parent.GameData.Nations[nationalityID].Nationality;

				if (parts.Length > 4)
				{
					this.parent.GameData.Players[playerID].GovernmentType = (GovernmentTypeEnum)int.Parse(parts[4], invariant);
				}

				if (parts.Length > 5)
				{
					int invention = (int)TechnologyAdvanceEnum.Invention;
					ushort bit = (ushort)(1 << (invention & 0xf));
					ushort[] flags = this.parent.GameData.Players[playerID].DiscoveredTechnologyFlags;

					flags[invention >> 4] = (ushort)((parts[5] == "1") ? (flags[invention >> 4] | bit) : (flags[invention >> 4] & ~bit));
				}

				if (parts.Length > 6)
				{
					this.parent.GameData.Players[playerID].Ranking = short.Parse(parts[6], invariant);
				}

				this.parent.Var_d804 = 0;
				this.parent.Var_3934 = 1;

				// the words the game fills in before a leader speaks ($BUCKS, $RPLC1, $RPLC2), as a real meeting would
				this.parent.Array_30b8[2] = "100";
				// (another civilization: slot 8 has no nation, and an empty name would start a line of the text with a space)
				int otherNationID = (nationalityID % 14) + 1;
				string otherNation = this.parent.GameData.Nations[(otherNationID == 8) ? 9 : otherNationID].Nation;
				this.parent.Array_30b8[1] = otherNation;
				this.parent.Array_30b8[3] = ((parts.Length > 3) ? parts[3] : "") switch
				{
					"*EXCHANGE" or "*TAKECIV" or "*GIVECIV" => "Bronze Working",
					"*CANCEL" => "demand",
					"*CRUSADE" => "agree to a",
					_ => otherNation
				};
				this.parent.Array_30b8[4] = "Pottery";

				TestProbe.Page = $"{meetingIndex + 1} {meeting}";
				F6_0000_16cd_MeetWithEmissary(playerID, -1, 0);

				this.Var_6b8e = variant;
				this.parent.Var_3936 = mood;
				this.Var_d76c = 12;
				if (parts.Length > 3 && parts[3] == "*RIVALS")
				{
					// (every nation to choose from: more than there is room for)
					this.parent.MenuBoxDialog.ShowInlineChoice("You must attack the evil:", Enumerable.Range(1, 14).Where(i => i != 8)
						.Select(i => this.parent.GameData.Nations[i].Nation).ToList(), 36, 139);
					F6_0000_16ac_RestoreGameScreen();
					continue;
				}

				this.parent.MenuBoxDialog.ShowInlineDialog(parts.Length > 3 && parts[3].Length > 0 ? this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection(parts[3]) :
					"Test: leader mood.\n Yes\n No\n", 36, 139);

				F6_0000_16ac_RestoreGameScreen();
			}

			TestProbe.Page = "";
		}
	}
}
