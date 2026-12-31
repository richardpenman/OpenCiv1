using OpenCiv1.Graphics;
using OpenCiv1.UI;
using System.Text;

namespace OpenCiv1
{
	public class StartGameMenu
	{
		private OpenCiv1Game parent;

		public StartGameMenu(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		/// <summary>
		/// Init the new game data and ask for game parameters
		/// </summary>
		public void F5_0000_0000_InitNewGameData()
		{
			//this.oCPU.Log.EnterBlock("F5_0000_0000()");

			// function body
			// Instruction address 0x0000:0x0024, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);

			this.parent.Var_aa_Screen0_Rectangle.FontID = 7;

			// Instruction address 0x0000:0x0056, size: 5
			this.parent.GameData.DifficultyLevel = (short)this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox(
				"Difficulty Level...\n Chieftain (easiest)\n Warlord\n Prince\n King\n Emperor (toughest)\n", 160, 35, false, false, true);

			if (this.parent.Var_2fa2_DialogMousePressed)
			{
				MouseEvent mouseEvent = this.parent.GetMouseEvent();

				if (mouseEvent.Position.X < 135)
				{
					// Instruction address 0x0000:0x0090, size: 5
					this.parent.GameData.DifficultyLevel = (short)this.parent.CommonTools.CheckValueRange((mouseEvent.Position.Y - 12) / 35, 0, 4);
				}
			}

			if (this.parent.GameData.DifficultyLevel < -1)
			{
				this.parent.GameData.DifficultyLevel = 0;
			}

			// Instruction address 0x0000:0x00c0, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 150, 200, 0);

			if ((this.parent.GameData.DifficultyLevel & 0x1) != 0)
			{
				// Instruction address 0x0000:0x00fb, size: 5
				this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle,
					80, (35 * this.parent.GameData.DifficultyLevel) + 6, 53, 47, this.parent.Var_aa_Screen0_Rectangle, 20, 100);
			}
			else
			{
				// Instruction address 0x0000:0x00fb, size: 5
				this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle,
					21, (35 * this.parent.GameData.DifficultyLevel) + 6, 53, 47, this.parent.Var_aa_Screen0_Rectangle, 20, 100);
			}

			// Instruction address 0x0000:0x0121, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 150, 0, 160, 200, this.parent.Var_aa_Screen0_Rectangle, 150, 0);

			StringBuilder competitionList = new();
			competitionList.Append("Level of Competition...\n ");
			competitionList.Append($"{GameData.MaxCivilizations} Civilizations\n ");

			for (int i = 7; i > 2; i--)
			{
				// Instruction address 0x0000:0x016b, size: 5
				competitionList.Append($"{i} Civilizations\n ");
			}

			do
			{
				// 7 civilizations, the original's first choice
				this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = 1;

				// Instruction address 0x0000:0x0188, size: 5
				this.parent.GameData.AIOpponentCount = (short)this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox(competitionList.ToString(), 160, 35, false, false, true);
			}
			while (this.parent.GameData.AIOpponentCount == -1);

			// Instruction address 0x0000:0x01a8, size: 5
			this.parent.GameData.AIOpponentCount = (short)((this.parent.GameData.AIOpponentCount == 0) ? GameData.MaxCivilizations - 1 :
				this.parent.CommonTools.CheckValueRange(7 - this.parent.GameData.AIOpponentCount, 2, 6));
			this.parent.GameData.SetCivilizations(this.parent.GameData.AIOpponentCount + 1);
			this.parent.GameData.ActiveCivilizations = (short)((0x1 << (this.parent.GameData.AIOpponentCount + 2)) - 1);

			for (int i = this.parent.GameData.AIOpponentCount; i >= 0; i--)
			{
				if ((this.parent.GameData.DifficultyLevel & 0x1) != 0)
				{
					// Instruction address 0x0000:0x01d6, size: 5
					this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle,
						80, (35 * this.parent.GameData.DifficultyLevel) + 6, 53, 47,
						this.parent.Var_aa_Screen0_Rectangle, (i * 2) + 20, (i * 3) + 100);
				}
				else
				{
					// Instruction address 0x0000:0x01d6, size: 5
					this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle,
						21, (35 * this.parent.GameData.DifficultyLevel) + 6, 53, 47,
						this.parent.Var_aa_Screen0_Rectangle, (i * 2) + 20, (i * 3) + 100);
				}
			}

			EmptyGameData();

			StringBuilder tribeList = new();

			tribeList.Append("Pick your tribe...\n ");

			// (each of the original's players can be one of two nations; in a big game all of them take part)
			int nationPairs = Math.Min(this.parent.GameData.AIOpponentCount + 1, 7);

			for (int i = 1; i <= nationPairs; i++)
			{
				// Instruction address 0x0000:0x033d, size: 5
				tribeList.Append($"{this.parent.GameData.Nations[i].Nationality}\n ");
			}

			for (int i = 1; i <= nationPairs; i++)
			{
				// Instruction address 0x0000:0x0377, size: 5
				tribeList.Append($"{this.parent.GameData.Nations[8 + i].Nationality}\n ");
			}

			// Instruction address 0x0000:0x03ba, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 150, 0, 160, 200, this.parent.Var_aa_Screen0_Rectangle, 150, 0);

			// Instruction address 0x0000:0x03d3, size: 5
			this.parent.GameData.HumanPlayerID = (short)this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox(tribeList.ToString(), 160, 35, false, false, true);

			if (this.parent.GameData.IsBigGame || this.parent.GameData.HumanPlayerID <= this.parent.GameData.AIOpponentCount)
			{
				this.parent.GameData.HumanPlayerID++;
			}
			else
			{
				this.parent.GameData.HumanPlayerID = (short)((this.parent.GameData.HumanPlayerID - this.parent.GameData.AIOpponentCount) + 8);
			}

			if (this.parent.GameData.DifficultyLevel == 0)
			{
				this.parent.GameData.GameSettingFlags.InstantAdvice = true;
			}

			// Another indexing error. Value this.oParent.GameState.HumanPlayerID is equal
			// to nationality selected and not actual ID, but later in code it is forced to 0-7 by value & 7,
			// so we will use this value instead
			// (in a big game every nation is a player, and the value is the player's ID)
			int humanPlayerID = this.parent.GameData.IsBigGame ? this.parent.GameData.HumanPlayerID : this.parent.GameData.HumanPlayerID & 7;
			this.parent.GameData.Players[humanPlayerID].ResearchTechnologyID = -1;

			// Instruction address 0x0000:0x0410, size: 5
			this.parent.GameData.NextPlayerHistoryRankingTurn += (short)this.parent.GameRNG.Next(50);

			for (int i = 0; i < 12; i++)
			{
				this.parent.GameData.Players[humanPlayerID].PalaceLevels[i] = (short)(((i > 2 && i < 6) || i > 8) ? 0 : -1);
				this.parent.GameData.Players[humanPlayerID].PalaceTypes[i] = 0;
			}

			this.parent.GameData.Players[humanPlayerID].Nationality = "";

			if (this.parent.GameData.HumanPlayerID != 0)
			{
				int upperID = (this.parent.GameData.HumanPlayerID > 7) ? 1 : 0;
				this.parent.GameData.HumanPlayerID = (short)humanPlayerID;

				if (this.parent.GameData.IsBigGame)
				{
					this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].NationalityID = (short)GameData.NationOfPlayer(this.parent.GameData.HumanPlayerID);
				}
				else if (upperID != 0)
				{
					this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].NationalityID = (short)(this.parent.GameData.HumanPlayerID + 8);
				}
				else
				{
					this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].NationalityID = this.parent.GameData.HumanPlayerID;
				}

				this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Name =
					this.parent.GameData.Nations[this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].NationalityID].Leader;

				this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Nationality =
					this.parent.GameData.Nations[this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].NationalityID].Nationality;

				if (string.IsNullOrEmpty(this.parent.GameData.Nations[this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].NationalityID].Nation))
				{
					this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Nation = this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Nationality + "s";
				}
				else
				{
					this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Nation = 
						this.parent.GameData.Nations[this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].NationalityID].Nation;
				}
			}
			else
			{
				// Instruction address 0x0000:0x047f, size: 5
				this.parent.GameData.HumanPlayerID = (short)(this.parent.GameRNG.Next(this.parent.GameData.AIOpponentCount) + 1);

				this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Name =
					this.parent.GameData.Nations[this.parent.GameData.HumanPlayerID].Leader;

				// For example 'Zulus', 'Americans', etc.
				this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Nation =
					this.parent.GameData.Nations[this.parent.GameData.HumanPlayerID].Nation;

				// For example 'Zulu', 'American', etc.
				this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Nationality =
					this.parent.GameData.Nations[this.parent.GameData.HumanPlayerID].Nationality;

				this.parent.TextBoxDialogues.F23_0000_0173_TribeNameDialog();

				this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].NationalityID = this.parent.GameData.HumanPlayerID;
			}

			// Instruction address 0x0000:0x0587, size: 5
			this.parent.DrawTools.DrawCenteredStringToScreen0(
				this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Nation, 46, 92, 15);

			// the world may still be in the making (see MapInitAndIntro.StartNewMap)
			this.parent.MapInitAndIntro.WaitForNewMap();

			for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
			{
				F5_0000_07c7_InitPlayerData(i);
			}

			F5_0000_0fe6_CompensatePoorStarts();

			this.parent.GameData.PlayerFlags = (short)(0x1 << this.parent.GameData.HumanPlayerID);

			this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].TaxRate = 5;
			this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].ScienceTaxRate = 5;

			if (this.parent.GameData.DifficultyLevel == 0)
			{
				this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Coins = 50;
			}

			this.parent.GameData.PlayerIdentityFlags = 0;

			for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
			{
				if (this.parent.GameData.Players[i].NationalityID >= 8)
				{
					this.parent.GameData.PlayerIdentityFlags |= (short)(0x1 << i);
				}
			}

			// Instruction address 0x0000:0x0645, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 150, 0, 170, 200, 0);

			this.parent.TextBoxDialogues.F23_0000_00d6_PlayerNameDialog();

			this.parent.Var_aa_Screen0_Rectangle.FontID = 1;

			// Instruction address 0x0000:0x066e, size: 5
			this.parent.Array_30b8[3] = this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Name;

			// Instruction address 0x0000:0x0684, size: 5
			this.parent.Array_30b8[0] = this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Nation;

			StringBuilder startText = new();
			
			startText.Append(this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection("*INIT"));

			for (int i = 0; i < 72; i++)
			{
				// Instruction address 0x0000:0x06bd, size: 5
				if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(this.parent.GameData.HumanPlayerID, (TechnologyAdvanceEnum)i))
				{
					// Instruction address 0x0000:0x06d7, size: 5
					startText.Append($"{this.parent.GameData.TechnologyAdvances[i].Name}, ");
				}
			}

			// Instruction address 0x0000:0x0719, size: 5
			startText.Append("and Roads.\n");

			// Instruction address 0x0000:0x0738, size: 5
			this.parent.CommonTools.PlayTune(
				this.parent.GameData.Nations[this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].NationalityID].LongTune, 3);

			// Instruction address 0x0000:0x0759, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 15);

			// Instruction address 0x0000:0x0761, size: 5
			this.parent.UnitManagement.F0_1866_260e_DrawRandomFoodIcons();

			if ((this.parent.GameData.DifficultyLevel & 0x1) != 0)
			{
				// Instruction address 0x0000:0x0799, size: 5
				this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle,
					80, (35 * this.parent.GameData.DifficultyLevel) + 6, 53, 47, this.parent.Var_aa_Screen0_Rectangle, 134, 20);
			}
			else
			{
				// Instruction address 0x0000:0x0799, size: 5
				this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle,
					21, (35 * this.parent.GameData.DifficultyLevel) + 6, 53, 47, this.parent.Var_aa_Screen0_Rectangle, 134, 20);
			}

			// Init text fix, we don't want to cut lines here
			// Instruction address 0x0000:0x07b0, size: 5
			this.parent.DrawTools.DrawTextBlock(88, 81, startText.ToString().Replace('^', '\n'), 150, 0);

			// Instruction address 0x0000:0x07bd, size: 5
			this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();

			if (this.parent.GameData.IsBigGame)
			{
				// the pictures of the units were made before the number of civilizations was known
				F5_0000_1455_LoadBitmaps();
			}
		}

		/// <summary>
		/// The game's data as at the start of a new game: no cities, nothing discovered or seen, and the usual settings
		/// </summary>
		private void EmptyGameData()
		{
			this.parent.GameData.Year = -4000;
			this.parent.GameData.RuleDebugFlags = RuleDebugFlagEnum.DefaultValue;

			for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
			{
				this.parent.GameData.Cities[i].NameID = 0xff;
				this.parent.GameData.Cities[i].Status = CityStatusEnum.Invalid;
			}

			for (int i = 0; i < 256; i++)
			{
				this.parent.GameData.CityPositions[i] = OpenCiv1Game.InvalidPosition;
			}

			for (int i = 0; i < 72; i++)
			{
				this.parent.GameData.TechnologyFirstDiscoveredBy[i] = 0;
			}

			for (int i = 0; i < 22; i++)
			{
				this.parent.GameData.WonderCityID[i] = -1;
			}

			for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
			{
				this.parent.GameData.Players[i].NationalityID = -1;

				F5_0000_1d1a_InitSpaceshipData(i);
			}

			for (int i = 0; i < 80; i++)
			{
				for (int j = 0; j < 50; j++)
				{
					this.parent.GameData.MapVisibility[i, j] = 0;
				}
			}

			this.parent.GameData.GameSettingFlags.InstantAdvice = false;
			this.parent.GameData.GameSettingFlags.AutoSave = true;
			this.parent.GameData.GameSettingFlags.EndOfTurn = false;
			this.parent.GameData.GameSettingFlags.Animations = true;
			this.parent.GameData.GameSettingFlags.Sound = true;
			this.parent.GameData.GameSettingFlags.EnemyMoves = true;
			this.parent.GameData.GameSettingFlags.EncyclopediaText = true;
			this.parent.GameData.GameSettingFlags.BuildPalace = true;

			if (this.parent.Var_1a30_SoundDriverType == 'N')
			{
				this.parent.GameData.GameSettingFlags.Sound = false;
			}
		}

		/// <summary>
		/// Starts a game of computer players alone, without the menus (see <see cref="OpenCiv1Game.BotsOnly"/>)
		/// </summary>
		/// <param name="civilizations">The number of civilizations, from 3 to 14</param>
		/// <param name="difficulty">0 (Chieftain) to 4 (Emperor); at 3 the computer pays the same costs as a human</param>
		/// <param name="seed">The same seed gives the same world and the same random numbers</param>
		/// <param name="humanSeat">The civilization that has the human player's place, for <see cref="OpenCiv1Game.Seat"/>, or 0 for none</param>
		public void StartBotGame(int civilizations, int difficulty, int seed, int humanSeat = 0, bool earth = false)
		{
			for (int i = 0; i < 3; i++)
			{
				this.parent.Graphics.AllocateScreen(i);
			}

			this.parent.BotsOnly = true;
			this.parent.Var_1a30_SoundDriverType = 'N';
			this.parent.GameData.RandomSeed = (ushort)(seed & 0x7fff);
			this.parent.GameRNG = new IRB.RNG.MT19937(this.parent.GameData.RandomSeed);

			this.parent.Var_7ef6_PlanetLandMass = 1;
			this.parent.Var_7ef8_PlanetTemperature = 1;
			this.parent.Var_7efa_PlanetClimate = 1;
			this.parent.Var_7efc_PlanetAge = 1;
			this.parent.Var_d76a_EarthMap = earth;
			this.parent.MapInitAndIntro.MakeMap();
			this.parent.Graphics.NoScreen = true;

			this.parent.GameData.DifficultyLevel = (short)difficulty;
			this.parent.GameData.AIOpponentCount = (short)(civilizations - 1);
			this.parent.GameData.SetCivilizations(civilizations);
			this.parent.GameData.ActiveCivilizations = (short)((0x1 << (civilizations + 1)) - 1);
			EmptyGameData();
			this.parent.GameData.GameSettingFlags.AutoSave = false;
			this.parent.GameData.GameSettingFlags.Animations = false;
			this.parent.GameData.GameSettingFlags.EnemyMoves = false;
			this.parent.GameData.GameSettingFlags.BuildPalace = false;
			this.parent.GameData.NextPlayerHistoryRankingTurn = short.MaxValue;
			this.parent.GameData.HumanPlayerID = (short)humanSeat;
			this.parent.GameData.PlayerFlags = 0;

			if (humanSeat != 0)
				this.parent.GameData.Players[humanSeat].NationalityID = (short)(this.parent.GameData.IsBigGame ? GameData.NationOfPlayer(humanSeat) : humanSeat);

			for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
			{
				F5_0000_07c7_InitPlayerData(i);
			}

			F5_0000_0fe6_CompensatePoorStarts();

			if (humanSeat != 0)
			{
				// (as for a human who starts a game from the menus)
				this.parent.GameData.PlayerFlags = (short)(0x1 << humanSeat);
				this.parent.GameData.Players[humanSeat].TaxRate = 5;
				this.parent.GameData.Players[humanSeat].ScienceTaxRate = 5;

				if (difficulty == 0)
					this.parent.GameData.Players[humanSeat].Coins = 50;
			}

			this.parent.GameData.PlayerIdentityFlags = 0;

			for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
			{
				if (this.parent.GameData.Players[i].NationalityID >= 8)
				{
					this.parent.GameData.PlayerIdentityFlags |= (short)(0x1 << i);
				}
			}

			this.parent.Var_dc48_GameEndType = 0;
		}

		/// <summary>
		/// ?
		/// </summary>
		/// <param name="playerID"></param>
		/// <param name="secession">In a civil war: a destroyed nation can come back, which otherwise only happens in a game where
		/// two nations share a player</param>
		/// <returns></returns>
		public bool F5_0000_07c7_InitPlayerData(int playerID, bool secession = false)
		{
			//this.oCPU.Log.EnterBlock($"F5_0000_07c7({playerID})");

			// function body
			int[] cityCount = new int[16];

			if (playerID != this.parent.GameData.HumanPlayerID || this.parent.GameData.TurnCount == 0)
			{
				this.parent.GameData.Players[playerID].SpaceshipPopulation = 0;
				this.parent.GameData.Players[playerID].HistoryRankingScore = 0;
				this.parent.GameData.Players[playerID].DiscoveredTechnologyCount = 0;
				this.parent.GameData.Players[playerID].ResearchProgress = 0;
				this.parent.GameData.Players[playerID].Coins = 0;
				this.parent.GameData.Players[playerID].GovernmentType = GovernmentTypeEnum.Despotism;
				this.parent.GameData.Players[playerID].TaxRate = 4;
				this.parent.GameData.Players[playerID].ScienceTaxRate = 4;

				for (int i = 0; i < 16; i++)
				{
					this.parent.GameData.Players[playerID].Continents[i].Strategy = 0;
					cityCount[i] = 0;

					for (int j = 1; j < this.parent.GameData.PlayerCount; j++)
					{
						cityCount[i] += this.parent.GameData.Players[j].Continents[i].CityCount;
					}
				}

				this.parent.GameData.Players[playerID].CityCount = 0;
				this.parent.GameData.Players[playerID].UnitCount = 0;
				this.parent.GameData.Players[playerID].MapCellCount = 1;
				this.parent.GameData.Players[playerID].SettlerCount = 1;
				this.parent.GameData.Players[playerID].ContactPlayerCount = -1;

				for (int i = 0; i < this.parent.GameData.Players[playerID].TechnologyAcquiredFrom.Length; i++)
				{
					this.parent.GameData.Players[playerID].TechnologyAcquiredFrom[i] = -1;
				}

				for (int i = 0; i < 128; i++)
				{
					this.parent.GameData.Players[playerID].Units[i].UnitType = UnitTypeEnum.None;
					this.parent.GameData.Players[playerID].Units[i].Status = 0;
				}

				this.parent.GameData.Players[playerID].Score = 0;

				if (playerID == this.parent.GameData.HumanPlayerID)
				{
					// Instruction address 0x0000:0x08f4, size: 5
					this.parent.DrawTools.FillRectangle(this.parent.Var_19e8_Screen2_Rectangle, 240, 0, 80, 50, 0);
				}

				// Instruction address 0x0000:0x08ff, size: 5
				this.parent.AIEngine.ClearPlayerContinentPolicies(playerID);

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					this.parent.GameData.Players[playerID].Diplomacy[i] = DiplomacyFlagsEnum.None;
					this.parent.GameData.Players[i].Diplomacy[playerID] = DiplomacyFlagsEnum.None;
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					this.parent.GameData.Players[playerID].UnitsDestroyed[i] = 0;
				}

				for (int i = 0; i < 5; i++)
				{
					this.parent.GameData.Players[playerID].DiscoveredTechnologyFlags[i] = 0;
				}

				if (this.parent.GameData.TurnCount != 0)
				{
					for (int i = 0; i < 72; i++)
					{
						// Instruction address 0x0000:0x0967, size: 5
						if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(this.parent.GameData.HumanPlayerID, (TechnologyAdvanceEnum)i) &&
							this.parent.GameData.GetFirstDiscoverer(i) != 0 &&
							this.parent.GameData.GetFirstDiscoverer(i) != this.parent.GameData.HumanPlayerID &&
							this.parent.GameRNG.Next(2) == 0)
						{
							// Instruction address 0x0000:0x09b2, size: 5
							this.parent.GameEngine.F0_1ade_1d2e_ResearchFinished(playerID, playerID, (TechnologyAdvanceEnum)i);
						}
					}
				}

				if (playerID != 0)
				{
					if ((this.parent.GameData.ActiveCivilizations & (0x1 << playerID)) != 0)
					{
						// Find available NationalityID for an AI player
						if (this.parent.GameData.IsBigGame)
						{
							this.parent.GameData.Players[playerID].NationalityID = (short)GameData.NationOfPlayer(playerID);
						}
						else if (playerID != this.parent.GameData.HumanPlayerID)
						{
							if (this.parent.GameData.TurnCount == 0)
							{
								bool flag = false;

								while (!flag)
								{
									// Instruction address 0x0000:0x09f9, size: 5
									this.parent.GameData.Players[playerID].NationalityID = (short)this.parent.GameRNG.Next(16);
									flag = true;

									if ((this.parent.GameData.Players[playerID].NationalityID & 7) != playerID)
									{
										flag = false;
									}

									for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
									{
										if (i != playerID && this.parent.GameData.Players[i].NationalityID == this.parent.GameData.Players[playerID].NationalityID)
										{
											flag = false;
										}
									}
								}
							}
							else
							{
								// Don't know if this is correct, respawned AI NationalityID should be checked!
								this.parent.GameData.Players[playerID].NationalityID ^= 8;
							}
						}

						// Find up a suitable starting position for a first unit
						int xStart;
						int yStart;
						int buildScore;
						int tryCount = 0;

					L0a5e:
						// Instruction address 0x0000:0x0a62, size: 5
						xStart = this.parent.GameRNG.Next(64) + 8;
						yStart = this.parent.GameRNG.Next(34) + 8;

						if (this.parent.MapManagement.GetTerrainType(xStart, yStart) == TerrainTypeEnum.Water ||
							this.parent.MapManagement.F0_2aea_1894_CellHasMinorTribeHut(xStart, yStart, this.parent.MapManagement.GetTerrainType(xStart, yStart))) goto L0a5e;

					int distance;
					int cityID = this.parent.MapManagement.FindNearestCity(xStart, yStart);

						if (cityID == -1)
						{
							distance = 30;
						}
						else
						{
							// Instruction address 0x0000:0x0abf, size: 5
							distance = this.parent.MapManagement.GetDistance(xStart, yStart, this.parent.GameData.Cities[cityID].Position);
						}

						if (this.parent.GameData.TurnCount == 0)
						{
							for (int j = 1; j < playerID; j++)
							{
								// Instruction address 0x0000:0x0af2, size: 5
								int newDistance = this.parent.MapManagement.GetDistance(xStart, yStart, this.parent.GameData.Players[j].Units[0].Position);

								if (newDistance < distance)
								{
									distance = newDistance;
								}
							}
						}

						// Instruction address 0x0000:0x0b24, size: 5
						buildScore = this.parent.MapManagement.GetBuildLocationScore(xStart, yStart);

						tryCount++;

						if (tryCount <= 2000 || (playerID == this.parent.GameData.HumanPlayerID && this.parent.GameData.TurnCount == 0))
						{
							// Instruction address 0x0000:0x0b54, size: 5
							if ((12 - (tryCount / 32)) > buildScore || distance < (10 - (tryCount / 64)) ||
								this.parent.GameData.Continents[this.parent.MapManagement.F0_2aea_1942_GetGroupID(xStart, yStart)].BuildSiteCount < (32 - (this.parent.GameData.TurnCount / 16) - (tryCount / 64)) ||
								(this.parent.GameData.Year > 0 && cityCount[this.parent.MapManagement.F0_2aea_1942_GetGroupID(xStart, yStart)] != 0)) goto L0a5e;
						}

						if (this.parent.GameData.TurnCount == 0 && this.parent.Var_d76a_EarthMap)
						{
							GPoint[] earthStarts = CustomAssets.HasReplacement("MAP.PIC") ? OpenCiv1Game.ReplacementEarthStarts : this.parent.Array_35da;

							xStart = earthStarts[this.parent.GameData.Players[playerID].NationalityID].X;
							yStart = earthStarts[this.parent.GameData.Players[playerID].NationalityID].Y;

							// a safety net for other replacement maps: a start square in the sea would stop the game, so use the nearest land
							if (this.parent.MapManagement.GetTerrainType(xStart, yStart) == TerrainTypeEnum.Water)
							{
								GPoint land = NearestLand(xStart, yStart);
								xStart = land.X;
								yStart = land.Y;
							}

							tryCount = 0;
						}

						// (in a big game every nation has its own place already: none comes back as another)
						if (this.parent.GameData.TurnCount != 0 &&
							((this.parent.GameData.IsBigGame && !secession) || (!this.parent.GameData.IsBigGame && this.parent.GameData.Players[playerID].NationalityID > 7 && (this.parent.GameData.PlayerIdentityFlags & (0x1 << playerID)) != 0) ||
								(!this.parent.GameData.IsBigGame && this.parent.GameData.Players[playerID].NationalityID < 8 && (this.parent.GameData.PlayerIdentityFlags & (0x1 << playerID)) == 0)))
						{
							tryCount = 2000;
						}

						if (playerID != this.parent.GameData.HumanPlayerID)
						{
							this.parent.GameData.Players[playerID].ScienceTaxRate = (short)(this.parent.GameData.Nations[this.parent.GameData.Players[playerID].NationalityID].Ideology + 3);
							this.parent.GameData.Players[playerID].TaxRate = (short)(9 - this.parent.GameData.Players[playerID].ScienceTaxRate);
						}

						if ((-((50 * this.parent.GameData.DifficultyLevel) - 350) < this.parent.GameData.TurnCount || tryCount >= 2000) &&
							playerID != this.parent.GameData.HumanPlayerID)
						{
							if (!this.parent.GameData.IsBigGame)
								this.parent.GameData.Players[playerID].NationalityID ^= 8;

							this.parent.GameData.ActiveCivilizations &= (short)(~(0x1 << playerID));

							if (((0x1 << this.parent.GameData.HumanPlayerID) | 0x1) == this.parent.GameData.ActiveCivilizations)
							{
								this.parent.Var_dc48_GameEndType = 1;
								this.parent.Var_b884 = 1;
							}

							return false;
						}

						// Initialize player Name, Nationality and Nation
						this.parent.GameData.Players[playerID].Name = this.parent.GameData.Nations[this.parent.GameData.Players[playerID].NationalityID].Leader;

						if (playerID != this.parent.GameData.HumanPlayerID || string.IsNullOrEmpty(this.parent.GameData.Players[playerID].Nationality))
						{
							this.parent.GameData.Players[playerID].Nationality = this.parent.GameData.Nations[this.parent.GameData.Players[playerID].NationalityID].Nationality;
							this.parent.GameData.Players[playerID].Nation = this.parent.GameData.Nations[this.parent.GameData.Players[playerID].NationalityID].Nation;
						}

						// Create an Initial Settler unit
						this.parent.MapManagement.F0_2aea_138c_SetCityOwner(xStart, yStart, playerID);
						this.parent.UnitManagement.F0_1866_0cf5_CreateUnit(playerID, UnitTypeEnum.Settler, xStart, yStart);

						this.parent.GameData.Players[playerID].XStart = (short)xStart;

						// For AI players created later in game, delete units that are too far from the starting position
						for (int i = 0; i < 128; i++)
						{
							if (this.parent.GameData.Players[0].Units[i].UnitType != UnitTypeEnum.None &&
								this.parent.MapManagement.GetDistance(xStart, yStart, this.parent.GameData.Players[0].Units[i].Position) < 9)
							{
								// Instruction address 0x0000:0x0e18, size: 5
								this.parent.UnitManagement.F0_1866_0f10_DeleteUnit(0, i);
							}
						}

						this.parent.GameData.Players[playerID].DiscoveredTechnologyCount = 1;

						for (int i = 0; i < 28; i++)
						{
							this.parent.GameData.Players[playerID].LostUnits[i] = 0;
							this.parent.GameData.Players[playerID].ActiveUnits[i] = 0;
							this.parent.GameData.Players[playerID].UnitsInProduction[i] = 0;
						}
					}
				}
				else
				{
					// Initialize Barbarians
					// Player 0 is the Barbarian but it is never given a nationality or name.
					// We need to fix that as the game doesn't function properly without this data!
					// NationalityID 0 is the Barbarian entry the nations table already provides.
					this.parent.GameData.Players[playerID].NationalityID = 0;
					this.parent.GameData.Players[playerID].Name = this.parent.GameData.Nations[0].Leader;
					this.parent.GameData.Players[playerID].Nation = this.parent.GameData.Nations[0].Nation;
					this.parent.GameData.Players[playerID].Nationality = this.parent.GameData.Nations[0].Nationality;

					this.parent.GameData.Players[playerID].DiscoveredTechnologyCount = 0;

					for (int i = 0; i < 28; i++)
					{
						this.parent.GameData.Players[playerID].LostUnits[i] = 0;
						this.parent.GameData.Players[playerID].ActiveUnits[i] = 0;
						this.parent.GameData.Players[playerID].UnitsInProduction[i] = 0;
					}
				}

				return true;
			}

			return false;
		}

		/// <summary>
		/// This function tests if a AI player has no more cities. 
		/// If the city count is zero the player is marked as destroyed and all units that belong to the AI player are deleted.
		/// The function doesn't take into account settlers which could create new cities.
		/// </summary>
		/// <param name="playerID">AI player to test</param>
		/// <param name="playerID1">The player that destroyed the last city</param>
		public void F5_0000_0e6c_TestIfAIPlayerIsDestroyed(int playerID, int playerID1)
		{
			//this.oCPU.Log.EnterBlock($"F5_0000_0e6c({playerID}, {playerID1})");

			// function body
			if (playerID != 0 && playerID != this.parent.GameData.HumanPlayerID)
			{
				int cityCount = 0;

				for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
				{
					if (this.parent.GameData.Cities[i].Status != CityStatusEnum.Invalid && this.parent.GameData.Cities[i].PlayerID == playerID)
					{
						cityCount++;
					}
				}

				if (cityCount == 0)
				{
					if (this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Diplomacy[playerID].HasFlag(DiplomacyFlagsEnum.EmbassyEstablished))
					{
						this.parent.Var_2f9e_MessageBoxStyle = MenuBoxReportTypeEnum.ForeignMinisterReport;
					}
					else
					{
						this.parent.Var_2f9e_MessageBoxStyle = MenuBoxReportTypeEnum.TravelersReport;
					}


					if (playerID1 == this.parent.GameData.HumanPlayerID)
					{
						this.parent.Var_2f9e_MessageBoxStyle = MenuBoxReportTypeEnum.DefenseMinisterReport;
					}

					// A civilization can end in three ways, and the destroying player tells them apart:
					//   -1  no attacker at all, for example its last city built a settler or starved
					//    0  the barbarians took the last city
					//   >0  another civilization conquered it
					this.parent.MenuBoxDialog.ShowDialog((playerID1 >= 0) ?
						$"{this.parent.GameData.Players[playerID].Nationality}\ncivilization\ndestroyed\nby {this.parent.GameData.Players[playerID1].Nation}!\n" :
						$"{this.parent.GameData.Players[playerID].Nationality}\ncivilization\nhas died out!\n", 100, 80);

					// Instruction address 0x0000:0x0f3d, size: 5
					this.parent.Actions.F0_2459_05ee_SpaceshipArrivalFailed(playerID);

					// The replay stream stores the destroyer as a player index byte and the replay
					// reader indexes Players[] with it, so the "no attacker" sentinel must not reach
					// it: (byte)-1 would be 255 and index out of range. Record it as 0, which is what
					// this call has always written for the no-attacker case.
					// !!! This should be later fixed to properly record that the nation died out, or was destroyed by another player.
					this.parent.Replay.AddReplayData(13, (byte)((sbyte)playerID), (byte)((sbyte)playerID1));

					for (int i = 0; i < 128; i++)
					{
						if (this.parent.GameData.Players[playerID].Units[i].UnitType != UnitTypeEnum.None)
						{
							// Instruction address 0x0000:0x0f7d, size: 5
							this.parent.UnitManagement.F0_1866_0f10_DeleteUnit(playerID, i);
						}
					}

					ushort visibilityMask = (ushort)(~(0x1 << playerID));

					for (int j = 0; j < 80; j++)
					{
						for (int k = 0; k < 50; k++)
						{
							this.parent.GameData.MapVisibility[j, k] &= visibilityMask;
						}
					}

					F5_0000_07c7_InitPlayerData(playerID);
				}
			}
		}

		/// <summary>
		/// Rates every civilization's starting place, and gives those with a much worse one than the best a second Settlers
		/// unit and free technologies
		/// </summary>
		private void F5_0000_0fe6_CompensatePoorStarts()
		{
			GameData data = this.parent.GameData;
			int[] ratings = new int[this.parent.GameData.PlayerCount];
			int bestRating = 0;

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				if (data.Players[i].Units[0].UnitType == UnitTypeEnum.None)
					continue;

				GPoint start = data.Players[i].Units[0].Position;
				int groupID = this.parent.MapManagement.F0_2aea_1942_GetGroupID(start.X, start.Y);
				int nearest = int.MaxValue;

				for (int j = 1; j < this.parent.GameData.PlayerCount; j++)
				{
					GPoint other = data.Players[j].Units[0].Position;

					if (j != i && data.Players[j].Units[0].UnitType != UnitTypeEnum.None &&
						this.parent.MapManagement.F0_2aea_1942_GetGroupID(other.X, other.Y) == groupID)
					{
						nearest = Math.Min(nearest, this.parent.MapManagement.GetDistance(start, other));
					}
				}

				ratings[i] = nearest < 10 ? 0 : nearest < 20 ? 1 : nearest != int.MaxValue ? 2 : 4;

				int grasslandCount = 0;
				int riverCount = 0;

				for (int j = 0; j < 9; j++)
				{
					int x = this.parent.MapManagement.AdjustXPosition(start.X + this.parent.MoveDirections[j].X);
					int y = start.Y + this.parent.MoveDirections[j].Y;

					if (this.parent.MapManagement.ValidateMapCoordinates(x, y))
					{
						TerrainTypeEnum terrain = this.parent.MapManagement.GetTerrainType(x, y);
						grasslandCount += terrain == TerrainTypeEnum.Grassland ? 1 : 0;
						riverCount += terrain == TerrainTypeEnum.River ? 1 : 0;
					}
				}

				ratings[i] += riverCount > 1 ? 2 : grasslandCount >= 3 ? 1 : 0;

				int size = this.parent.MapManagement.F0_2aea_195d_GetMapGroupSize(start.X, start.Y) / 50;
				ratings[i] += size < 2 ? 0 : size < 4 ? 1 : 2;

				bestRating = Math.Max(bestRating, ratings[i]);
			}

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				if (data.Players[i].Units[0].UnitType == UnitTypeEnum.None)
					continue;

				if (bestRating - ratings[i] > 3)
				{
					ratings[i] += 3;
					this.parent.UnitManagement.F0_1866_0cf5_CreateUnit(i, UnitTypeEnum.Settler,
						data.Players[i].Units[0].Position.X, data.Players[i].Units[0].Position.Y);
				}

				for (int j = ratings[i]; j < bestRating; j++)
				{
					this.parent.GameEngine.F0_1ade_1584_SelectNextResearchField(i, 0);
				}
			}
		}

		/// <summary>
		/// This function loads all game bitmaps
		/// </summary>
		public void F5_0000_1455_LoadBitmaps()
		{
			//this.oCPU.Log.EnterBlock("F5_0000_1455()");

			// function body
			if (this.parent.GameData.IsBigGame)
			{
				this.parent.Array_1946_PlayerColours = PlayerPalette.BigGameLight;
				this.parent.Array_1956 = PlayerPalette.BigGameDark;
				this.parent.PlayerTextColours = PlayerPalette.BigGameText;
				this.parent.PlayerMapColours = PlayerPalette.BigGameMap;
			}
			else
			{
				this.parent.Array_1946_PlayerColours = PlayerPalette.NormalLight;
				this.parent.Array_1956 = PlayerPalette.NormalDark;
				this.parent.PlayerTextColours = PlayerPalette.NormalLight;
				this.parent.PlayerMapColours = PlayerPalette.NormalLight;
			}

			this.parent.Graphics.SetPlayerPalette(this.parent.GameData.IsBigGame);

			// Instruction address 0x0000:0x147c, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "SP299.PIC", false);

			// Instruction address 0x0000:0x14a4, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 160, 50, 160, 150, this.parent.Var_19e8_Screen2_Rectangle, 160, 50);

			for (int i = 0; i < 3; i++)
			{
				// Instruction address 0x0000:0x14cb, size: 5
				this.parent.Array_df62[i] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, (42 * i) + 160, 142, 41, 58);
			}

			// Instruction address 0x0000:0x14f7, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "TER257.PIC", false);

			// The original game uses only the first variant for Tundra, Arctic, Swamp and Jungle (rows 6 - 9).
			// Custom terrain artwork provides all 16 neighbour variants for them as well, so they can blend.
			bool useAllTerrainVariants = CustomAssets.HasReplacement("TER257.PIC");

			// Replacement river pieces come in two halves of one long meander, alternated by map position (see MapManagement)
			this.parent.MapManagement.AlternateRiverPieces = CustomAssets.HasReplacement("SP257.PIC");

			// Custom terrain artwork with textures: the high resolution map is drawn from them (see TerrainRenderer)
			this.parent.MapManagement.Renderer = TerrainRenderer.Load();

			for (int i = 0; i < 10; i++)
			{
				for (int j = 0; j < 16; j++)
				{
					if (((i >= 6 && !useAllTerrainVariants) || this.parent.Var_1a3e != 0) && j != 0)
					{
						this.parent.Array_b886[i, j] = this.parent.Array_b886[i, j - 1];
					}
					else
					{
						// Instruction address 0x0000:0x154f, size: 5
						this.parent.Array_b886[i, j] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, j * 16, i * 16, 16, 16);
					}
				}
			}

			for (int i = 0; i < 8; i++)
			{
				for (int j = 0; j < 4; j++)
				{
					if (j < 2)
					{
						// Instruction address 0x0000:0x15a4, size: 5
						this.parent.Array_d294[i, j] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, (i * 16) + ((j & 1) * 8), 176, 8, 8);
					}
					else
					{
						// Instruction address 0x0000:0x15a4, size: 5
						this.parent.Array_d294[i, j] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, (i * 16) - ((j & 1) * 8) + 8, 184, 8, 8);
					}
				}
			}

			for (int i = 0; i < 4; i++)
			{
				// Instruction address 0x0000:0x1624, size: 5
				this.parent.Array_d2d4[i] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, (i * 16) + 128, 176, 16, 16);
			}

			// Instruction address 0x0000:0x16c2, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "SP257.PIC", false);

			byte[] palette;

			// Instruction address 0x0000:0x16d2, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0, "SP256.PAL", out palette); // 0xbdee

			if (palette.Length > 53)
			{
				for (int i = 0; i < 48; i++)
				{
					this.parent.Var_6b34[i] = palette[i + 6]; // 0xbdf4 (0xbdee + 6)
				}
			}

			for (int i = 0; i < 8; i++)
			{
				// Instruction address 0x0000:0x1714, size: 5
				this.parent.Array_b27a[i] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, i * 16, 48, 16, 16);

				// Instruction address 0x0000:0x1732, size: 5
				this.parent.Array_b29a[i] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, i * 16 + 128, 96, 16, 16);
			}

			// Instruction address 0x0000:0x1758, size: 5
			this.parent.Var_b2ba = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, 48, 32, 16, 16);

			for (int i = 1; i < 16; i++)
			{
				// Instruction address 0x0000:0x1782, size: 5
				this.parent.Array_6e00[i - 1] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, i * 16, 64, 16, 16);

				// Instruction address 0x0000:0x179c, size: 5
				this.parent.Array_6e00[i + 15] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, i * 16, 80, 16, 16);
			}

			for (int i = 0; i < 20; i++)
			{
				// Instruction address 0x0000:0x17d7, size: 5
				this.parent.Array_d21c[0, i] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, 7 * i + 160, 0, 7, 15); // 0xd21c

				// Instruction address 0x0000:0x17f4, size: 5
				this.parent.Array_d21c[1, i] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, 7 * i + 160, 16, 7, 15); // 0xd244

				// Instruction address 0x0000:0x1811, size: 5
				this.parent.Array_d21c[2,i] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, 7 * i + 160, 32, 7, 15); // 0xd26c
			}

			for (int i = 0; i < 4; i++)
			{
				// Instruction address 0x0000:0x1843, size: 5
				this.parent.Array_7eec[i] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, i * 16 + 80, 128, 16, 16);
			}

			for (int i = 0; i < 7; i++)
			{
				// Instruction address 0x0000:0x1877, size: 5
				this.parent.Array_d4ce[i] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, i * 16, 32, 16, 16);
			}

			this.parent.Array_d4ce[7] = this.parent.Var_6e92_MouseIconHandle;

			for (int i = 0; i < 8; i++)
			{
				// Instruction address 0x0000:0x18bf, size: 5
				this.parent.Array_d4ce[8 + i] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, (i & 3) * 8 + 129, (i & 4) * 2 + 33, 7, 7);
			}

			for (int i = 0; i < 9; i++)
			{
				// Instruction address 0x0000:0x18f6, size: 5
				this.parent.Array_6e96[i] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, i * 8, 128, 8, 16);
			}

			for (int i = 0; i < 16; i++)
			{
				// Instruction address 0x0000:0x192b, size: 5
				this.parent.Array_d4ce[16 + i] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, (i * 16) + 1, 113, 15, 15);
			}

			for (int i = 0; i < 8; i++)
			{
				// Instruction address 0x0000:0x1960, size: 5
				this.parent.Array_d4ce[32 + i] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, (i * 16) + 1, 97, 15, 15);
			}

			// Instruction address 0x0000:0x198b, size: 5
			this.parent.Var_b880 = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, 153, 41, 7, 7);
			
			// Instruction address 0x0000:0x19aa, size: 5
			this.parent.Var_df0c = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, 176, 128, 20, 9);

			for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
			{
				// Instruction address 0x0000:0x1a32, size: 5
				this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 160, 320, 32, this.parent.Var_19d4_Screen1_Rectangle, 0, 128);

				if (this.parent.Array_1946_PlayerColours[i] == 15)
				{
					// Instruction address 0x0000:0x1a61, size: 5
					this.parent.Graphics.F0_VGA_009a_ReplaceColor(this.parent.Var_19d4_Screen1_Rectangle, 0, 128, 320, 32, 15, 11);
				}

				if (this.parent.Array_1946_PlayerColours[i] == 7)
				{
					// Instruction address 0x0000:0x1a90, size: 5
					this.parent.Graphics.F0_VGA_009a_ReplaceColor(this.parent.Var_19d4_Screen1_Rectangle, 0, 128, 320, 32, 7, 3);
				}

				// Instruction address 0x0000:0x1ab8, size: 5
				this.parent.Graphics.F0_VGA_009a_ReplaceColor(this.parent.Var_19d4_Screen1_Rectangle, 0, 128, 320, 32, 10, this.parent.Array_1946_PlayerColours[i]);

				// Instruction address 0x0000:0x1adb, size: 5
				this.parent.Graphics.F0_VGA_009a_ReplaceColor(this.parent.Var_19d4_Screen1_Rectangle, 0, 128, 320, 32, 2, this.parent.Array_1956[i]);

				for (int j = 0; j < 28; j++)
				{
					// Instruction address 0x0000:0x19ee, size: 5
					this.parent.Array_d4ce[64 + (i * 32 + j)] = this.parent.Graphics.F0_VGA_0b85_ScreenToBitmap(1, (j % 20) * 16 + 1, ((j / 20) * 16) + 129, 15, 15);
				}
			}
		}

		/// <summary>
		/// ?
		/// </summary>
		public void F5_0000_1af6_LoadGovernmentImage()
		{
			//this.oCPU.Log.EnterBlock("F5_0000_1af6()");

			// function body
			// Instruction address 0x0000:0x1b17, size: 5
			int governmentFileID = (int)this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].GovernmentType / 2;
			bool ancientGovernment = true;

			if (this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].GovernmentType == GovernmentTypeEnum.Communist)
			{
				governmentFileID = 3;
			}
			else
			{
				// Instruction address 0x0000:0x1b48, size: 5
				if (this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(parent.GameData.HumanPlayerID, TechnologyAdvanceEnum.Invention))
				{
					ancientGovernment = false;
				}
			}

			// Instruction address 0x0000:0x1b60, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, $"GOVT{governmentFileID}{(ancientGovernment ? 'A' : 'M')}.PIC", false);

			// Instruction address 0x0000:0x1b84, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 160, 60, this.parent.Var_19e8_Screen2_Rectangle, 160, 140);
		}

		/// <summary>
		/// ?
		/// </summary>
		public void F5_0000_1ba2_ChangeGovernment()
		{
			//this.oCPU.Log.EnterBlock("F5_0000_1ba2()");

			// function body
			if (this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].GovernmentType != GovernmentTypeEnum.Anarchy)
			{
				// Instruction address 0x0000:0x1bb9, size: 5
				this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

				this.parent.News.F21_0000_0000_ShowNews(-2,
					$"{this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Nationality} government\nchanged to " +
					$"{this.parent.Array_1966_GovernmentNames[(int)this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].GovernmentType]}!\n");

				// Instruction address 0x0000:0x1c38, size: 5
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 100, 320, 100, 15);

				this.parent.Var_aa_Screen0_Rectangle.FontID = 6;

				// Instruction address 0x0000:0x1c58, size: 5
				this.parent.DrawTools.DrawCenteredStringToScreen0("New Cabinet:", 160, 102, 0);

				this.parent.Var_aa_Screen0_Rectangle.FontID = 2;

				for (int i = 0; i < 4; i++)
				{
					// Instruction address 0x0000:0x1cbb, size: 5
					this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19e8_Screen2_Rectangle, (40 * i) + 160, 140, 40, 60,
						this.parent.Var_aa_Screen0_Rectangle, (80 * i) + 20, 118);

					// Instruction address 0x0000:0x1c7c, size: 5
					this.parent.DrawTools.DrawCenteredStringToScreen0(this.parent.Array_2fac[i].Substring(0, this.parent.Array_2fac[i].Length - 1), 
						(80 * i) + 40, ((i & 1) != 0) ? 186 : 180, 0);
				}

				this.parent.Var_aa_Screen0_Rectangle.FontID = 1;

				// Instruction address 0x0000:0x1d06, size: 5
				this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);

				// Instruction address 0x0000:0x1d0b, size: 5
				this.parent.Actions.F0_2459_0918_WaitForKeyPressOrMouseClick();
			}
		}

		/// <summary>
		/// ?
		/// </summary>
		/// <param name="playerID"></param>
		public void F5_0000_1d1a_InitSpaceshipData(int playerID)
		{
			//this.oCPU.Log.EnterBlock($"F5_0000_1d1a_InitSpaceshipData({playerID})");

			// function body
			this.parent.GameData.Players[playerID].SpaceshipETAYear = -1;

			for (int i = 0; i < 15; i++)
			{
				for (int j = 0; j < 12; j++)
				{
					this.parent.GameData.Players[playerID].SpaceshipData[i, j] = -1;
				}
			}
		}

		/// <summary>
		/// The land square nearest to a position, searching outwards ring by ring; the position itself if there is no land near it.
		/// </summary>
		private GPoint NearestLand(int x, int y)
		{
			for (int radius = 1; radius < 20; radius++)
			{
				for (int dy = -radius; dy <= radius; dy++)
				{
					for (int dx = -radius; dx <= radius; dx++)
					{
						if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius)
							continue;

						int landX = this.parent.MapManagement.AdjustXPosition(x + dx);
						int landY = y + dy;

						if (landY > 1 && landY < 48 && this.parent.MapManagement.GetTerrainType(landX, landY) != TerrainTypeEnum.Water)
							return new GPoint(landX, landY);
					}
				}
			}

			return new GPoint(x, y);
		}
	}
}
