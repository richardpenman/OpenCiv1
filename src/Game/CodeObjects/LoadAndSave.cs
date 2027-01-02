using OpenCiv1.Graphics;
using System.Text;

namespace OpenCiv1
{
	public class LoadAndSave
	{
		private OpenCiv1Game parent;

		private int gameIndex = 0;

		// The last turn of the game that was played last, saved quietly each turn: the line after the original's ten files
		private const int LastTurnIndex = 10;
		private const string LastTurnFileName = "LASTTURN.SVE";

		private static string GetFileName(int index) => (index == LastTurnIndex) ? LastTurnFileName : $"CIVIL{index}.SVE";

		public LoadAndSave(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		/// <summary>
		/// Shows a load game dialog
		/// </summary>
		/// <returns></returns>
		public int ShowLoadGameDialog()
		{
			//this.oCPU.Log.EnterBlock($"F11_0000_0000({flag})");

			// function body

			/*LoadGameDialog? dialog = null;
			bool creatingWindow = true;

			Dispatcher.UIThread.Invoke(() => { try { dialog = new LoadGameDialog(this.parent); dialog.ShowDialog(this.parent.MainWindow); } finally { creatingWindow = false; } });

			while (creatingWindow) { Thread.Sleep(1); }

			while (dialog != null && !dialog.IsClosed) { Thread.Sleep(1); }//*/

			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 15);

			int availableGameIndexesBitmap = 0;
			StringBuilder loadGameList = new();

			loadGameList.Append("\x008cSelect Load File...\n");

			for (int i = 0; i < 10; i++)
			{
				bool success;

				loadGameList.Append(ReadGameInfoFromFile($"CIVIL{i}.SVE", out success));

				if (success)
				{
					availableGameIndexesBitmap |= (0x1 << i);
				}
			}

			string lastTurn = ReadGameInfoFromFile(LastTurnFileName, out bool hasLastTurn);

			if (hasLastTurn)
			{
				// the nation and the year: with the title and the name it could be too long for the screen
				loadGameList.Append($" Last turn: {lastTurn.Substring(lastTurn.LastIndexOf(", ") + 2)}");
				availableGameIndexesBitmap |= 0x1 << LastTurnIndex;
			}

			// Instruction address 0x0000:0x0087, size: 5
			this.gameIndex = this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox(loadGameList.ToString(), 48, 65, false, false, true);

			if (((0x1 << this.gameIndex) & availableGameIndexesBitmap) == 0)
			{
				this.gameIndex = -1;
			}

			if (this.gameIndex != -1 && !LoadGame(GetFileName(this.gameIndex), this.gameIndex))
			{
				this.gameIndex = -1;
			}

			return this.gameIndex;
		}

		/// <summary>
		/// Shows the load game dialog over the map while a game is played
		/// </summary>
		/// <returns>True if another game was loaded. If not, the game goes on and the map is shown again.</returns>
		public bool LoadGameWhilePlaying()
		{
			int oldGameIndex = this.gameIndex;

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			if (ShowLoadGameDialog() != -1)
				return true;

			this.gameIndex = oldGameIndex;
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);

			return false;
		}

		/// <summary>
		/// Reads an information from a saved game
		/// </summary>
		/// <param name="filename"></param>
		/// <param name="success"></param>
		/// <returns>True if command succeeded</returns>
		public string ReadGameInfoFromFile(string filename, out bool success)
		{
			//this.oCPU.Log.EnterBlock($"F11_0000_0103_ReadGameData(0x{filename:x4}, {flag})");

			// function body
			try
			{
				FileStream reader = new FileStream($"{OpenCiv1Game.ResourcePath}{filename}", FileMode.Open, FileAccess.Read);

				int players = ReadPlayerCount(reader);
				long start = reader.Position;

				reader.Seek(start + 2, SeekOrigin.Begin);
				int humanPlayerID = ReadInt16(reader);

				reader.Seek(start + 8, SeekOrigin.Begin);
				int currentYear = ReadInt16(reader);

				reader.Seek(start + 10, SeekOrigin.Begin);
				int gameDifficulty = ReadInt16(reader);

				reader.Seek(start + 16 + (humanPlayerID * 14), SeekOrigin.Begin);
				string humanPlayerName = ReadString(reader, 14);

				reader.Seek(start + 16 + (players * 14) + (humanPlayerID * 12), SeekOrigin.Begin);
				string humanNationName = ReadString(reader, 12);

				reader.Close();

				success = true;

				return $" {this.parent.Array_33a2_RulerTitles[gameDifficulty]} {humanPlayerName}, {humanNationName}/{Math.Abs(currentYear)}" + 
					((currentYear < 0) ? " BC\n" : " AD\n");
			}
			catch
			{
				success = false;

				return " (EMPTY)\n";
			}
		}

		// The start of a saved game with more than 7 civilizations. The rest is as in the original's file, with longer tables:
		// a line for each of the players, and more cities. (A file of the original starts with the turn's number.)
		private static readonly byte[] BigGameSignature = "OC14"u8.ToArray();

		/// <summary>
		/// Reads the start of a saved game: how many players it has
		/// </summary>
		private static int ReadPlayerCount(Stream reader)
		{
			byte[] signature = new byte[BigGameSignature.Length];

			if (reader.Read(signature, 0, signature.Length) == signature.Length && signature.AsSpan().SequenceEqual(BigGameSignature))
			{
				return GameData.MaxCivilizations + 1;
			}

			reader.Seek(0, SeekOrigin.Begin);

			return 8;
		}

		/// <summary>
		/// Reads the number of a city: -1 for none, and more than 127 only in a big game
		/// </summary>
		public static short ReadCityID(Stream reader, bool bigGame)
		{
			byte cityID = ReadUInt8(reader);

			return (bigGame && cityID != 0xff) ? cityID : (sbyte)cityID;
		}

		/// <summary>
		/// Loads a data from a save game
		/// </summary>
		/// <param name="filename"></param>
		/// <returns>True if command succeeded</returns>
		public bool LoadGame(string filename, int gameIndex)
		{
			//this.oCPU.Log.EnterBlock($"F11_0000_0103_LoadGame(0x{filename:x4}, {flag})");

			// function body
			bool result = LoadGameData(filename);

			//this.oParent.GameInitAndIntro.F7_0000_1440_ConstructWaterPath();

			if (gameIndex < 4)
			{
				this.parent.Var_df60 = 1;
			}
			else
			{
				this.parent.Var_df60 = 2;
			}

			this.parent.Var_3484 = -3;
			this.parent.GameData.SpaceshipFlags &= this.parent.GameData.IsBigGame ? ~0x1 : 0x7ffe;

			return result;
		}

		/// <summary>
		/// Saves the game quietly at the start of a turn (with AutoSave on), so that closing the game or the browser's page
		/// loses no more than that turn. The original saves only every 50 turns
		/// </summary>
		public void SaveLastTurn()
		{
			if (!this.parent.BotsOnly)
				SaveGameData(LastTurnFileName);
		}

		/// <summary>
		/// Show a save game dialog
		/// </summary>
		/// <param name="autoSave"></param>
		public void ShowSaveGameDialog(bool autoSave)
		{
			//this.CPU.Log.EnterBlock($"F11_0000_036a({autoSave})");

			// function body
			// All Top menus are saving the current screenshot, so should we in Save game shortcut
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 15);

			// Instruction address 0x0000:0x03d3, size: 5
			this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = this.parent.CommonTools.CheckValueRange(this.gameIndex, 0, 3);

			if (!autoSave)
			{
				StringBuilder saveGameList = new();

				saveGameList.Append("\x008cSelect Save File...\n");

				for (int i = 0; i < 4; i++)
				{
					bool temp;
					saveGameList.Append(ReadGameInfoFromFile($"CIVIL{i}.SVE", out temp));
				}

				// Instruction address 0x0000:0x03f5, size: 5
				this.gameIndex = this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox(saveGameList.ToString(), 48, 33, false, false, true);
			}
			else
			{
				// Auto Save function
				this.gameIndex = 4 + (((this.parent.GameData.TurnCount / 50) - 1) % 6);
			}

			if (this.gameIndex != -1)
			{
				this.parent.Var_db38 = 1;

				StringBuilder saveGameText = new();

				saveGameText.Append($" CIVIL{this.gameIndex}.SVE\n {this.parent.Array_33a2_RulerTitles[this.parent.GameData.DifficultyLevel]} ");
				saveGameText.Append($"{this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Name}\n {this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].Nation}");
				saveGameText.Append($"/{this.parent.GameEngine.YearToString(this.parent.GameData.Year)}");
				saveGameText.Append("\n ... save in progress.\n");

				// Instruction address 0x0000:0x05c3, size: 5
				this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox(saveGameText.ToString(), 64, 86, true, false, true);

				if (SaveGameData($"CIVIL{this.gameIndex}.SVE"))
				{
					this.parent.DrawTools.DrawCenteredStringToScreen0("Game has been saved.", 125, 132, 0);
					this.parent.DrawTools.DrawCenteredStringToScreen0("Press key to continue.", 125, 142, 0);
					this.parent.getch();
				}
				else
				{
					this.parent.DrawTools.DrawCenteredStringToScreen0("The current game was NOT saved.", 125, 132, 0);
					this.parent.DrawTools.DrawCenteredStringToScreen0("Press key to continue.", 125, 142, 0);
					this.parent.getch();
				}
			}

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);
		}

		/// <summary>
		/// Loads game data from a save game file
		/// </summary>
		/// <param name="filename"></param>
		/// <returns></returns>
		public bool LoadGameData(string filename)
		{
			filename = filename.ToUpper();

			//this.CPU.Log.EnterBlock($"F11_0000_083b_LoadGameData('{path}')");

			// function body
			bool bSuccess = false;
			string filenameWithoutExtension = Path.GetFileNameWithoutExtension(OpenCiv1Game.GetDOSFileName(filename));

			try
			{
				// read map file
				GBitmap? map;

				if ((map = GBitmap.FromPICFile($"{OpenCiv1Game.ResourcePath}{filenameWithoutExtension}.MAP", true)) == null)
					throw new Exception($"Can't read Map file '{filenameWithoutExtension}.MAP'");

				this.parent.GameData.Map = map;

				if (this.parent.Graphics.Screens.ContainsKey(3))
				{
					this.parent.Graphics.Screens.RemoveByKey(3);
				}

				this.parent.Graphics.Screens.Add(3, this.parent.GameData.Map);

				// read sve file
				FileStream reader = new FileStream($"{OpenCiv1Game.ResourcePath}{filenameWithoutExtension}.SVE", FileMode.Open);
				this.parent.GameData.SetCivilizations(ReadPlayerCount(reader) - 1);
				bool bigGame = this.parent.GameData.IsBigGame;

				this.parent.GameData.TurnCount = ReadInt16(reader);
				this.parent.GameData.HumanPlayerID = ReadInt16(reader);
				this.parent.GameData.PlayerFlags = ReadInt16(reader);
				this.parent.GameData.RandomSeed = ReadUInt16(reader);
				this.parent.GameData.Year = ReadInt16(reader);
				this.parent.GameData.DifficultyLevel = ReadInt16(reader);
				this.parent.GameData.ActiveCivilizations = ReadInt16(reader);
				this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].ResearchTechnologyID = ReadInt16(reader);

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					this.parent.GameData.Players[i].Name = ReadString(reader, 14);
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					this.parent.GameData.Players[i].Nation = ReadString(reader, 12);
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					this.parent.GameData.Players[i].Nationality = ReadString(reader, 11);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].Coins = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].ResearchProgress = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					for (int j = 0; j < this.parent.GameData.Players[i].ActiveUnits.Length; j++)
					{
						this.parent.GameData.Players[i].ActiveUnits[j] = ReadInt16(reader);
					}
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					for (int j = 0; j < this.parent.GameData.Players[i].UnitsInProduction.Length; j++)
					{
						this.parent.GameData.Players[i].UnitsInProduction[j] = ReadInt16(reader);
					}
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].DiscoveredTechnologyCount = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 5; j++)
					{
						this.parent.GameData.Players[i].DiscoveredTechnologyFlags[j] = ReadUInt16(reader);
					}
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].GovernmentType = (GovernmentTypeEnum)ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					for (int j = 0; j < this.parent.GameData.Players[i].Continents.Length; j++)
					{
						this.parent.GameData.Players[i].Continents[j].Strategy = (UnitStrategyTypeEnum)ReadInt16(reader);
					}
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < this.parent.GameData.PlayerCount; j++)
					{
						this.parent.GameData.Players[i].Diplomacy[j] = (DiplomacyFlagsEnum)ReadUInt16(reader);
					}
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].CityCount = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].UnitCount = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].MapCellCount = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].SettlerCount = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].TotalCitySize = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].MilitaryPower = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].Ranking = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].TaxRate = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].Score = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].ContactPlayerCount = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].XStart = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].NationalityID = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 16; j++)
					{
						this.parent.GameData.Players[i].Continents[j].Attack = ReadInt16(reader);
					}
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 16; j++)
					{
						this.parent.GameData.Players[i].Continents[j].Defense = ReadInt16(reader);
					}
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					for (int j = 0; j < this.parent.GameData.Players[i].Continents.Length; j++)
					{
						this.parent.GameData.Players[i].Continents[j].CityCount = ReadInt16(reader);
					}
				}

				for (int i = 0; i < 16; i++)
				{
					this.parent.GameData.Continents[i].Size = ReadInt16(reader);
				}
				reader.Seek(48 * 2, SeekOrigin.Current);

				for (int i = 0; i < 16; i++)
				{
					this.parent.GameData.Oceans[i].Size = ReadInt16(reader);
				}
				reader.Seek(48 * 2, SeekOrigin.Current);

				for (int i = 0; i < 16; i++)
				{
					this.parent.GameData.Continents[i].BuildSiteCount = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.ScoreGraphData.Length; i++)
				{
					this.parent.GameData.ScoreGraphData[i] = ReadUInt8(reader);
				}

				for (int i = 0; i < this.parent.GameData.PeaceGraphData.Length; i++)
				{
					this.parent.GameData.PeaceGraphData[i] = ReadUInt8(reader);
				}

				for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
				{
					this.parent.GameData.Cities[i] = City.FromStream(i, reader, bigGame);
				}

				for (int i = 0; i < 28; i++)
				{
					this.parent.GameData.Units[i] = UnitDefinition.FromStream(reader);
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 128; j++)
					{
						this.parent.GameData.Players[i].Units[j] = Unit.FromStream(j, reader, bigGame);
					}
				}

				for (int i = 0; i < 80; i++)
				{
					for (int j = 0; j < 50; j++)
					{
						this.parent.GameData.MapVisibility[i, j] = bigGame ? ReadUInt16(reader) : ReadUInt8(reader);
					}
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 16; j++)
					{
						this.parent.GameData.Players[i].ContinentPolicies[j].UnitRoleType = (UnitStrategyTypeEnum)((sbyte)ReadUInt8(reader));
					}
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 16; j++)
					{
						this.parent.GameData.Players[i].ContinentPolicies[j].Policy = (sbyte)ReadUInt8(reader);
					}
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 16; j++)
					{
						this.parent.GameData.Players[i].ContinentPolicies[j].Position =new((sbyte)ReadUInt8(reader),0);
					}
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 16; j++)
					{
						this.parent.GameData.Players[i].ContinentPolicies[j].Position = new(this.parent.GameData.Players[i].ContinentPolicies[j].Position.X, (sbyte)ReadUInt8(reader));
					}
				}

				for (int i = 0; i < this.parent.GameData.TechnologyFirstDiscoveredBy.Length; i++)
				{
					this.parent.GameData.TechnologyFirstDiscoveredBy[i] = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < this.parent.GameData.PlayerCount; j++)
					{
						this.parent.GameData.Players[i].UnitsDestroyed[j] = ReadInt16(reader);
					}
				}

				for (int i = 0; i < this.parent.GameData.CityNames.Length; i++)
				{
					this.parent.GameData.CityNames[i] = ReadString(reader, 13);
				}

				this.parent.GameData.ReplayDataLength = ReadInt16(reader);

				for (int i = 0; i < this.parent.GameData.ReplayData.Length; i++)
				{
					this.parent.GameData.ReplayData[i] = ReadUInt8(reader);
				}

				for (int i = 0; i < this.parent.GameData.WonderCityID.Length; i++)
				{
					this.parent.GameData.WonderCityID[i] = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					for (int j = 0; j < this.parent.GameData.Players[i].LostUnits.Length; j++)
					{
						this.parent.GameData.Players[i].LostUnits[j] = ReadInt16(reader);

					}
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					for (int j = 0; j < this.parent.GameData.Players[i].TechnologyAcquiredFrom.Length; j++)
					{
						this.parent.GameData.Players[i].TechnologyAcquiredFrom[j] = (sbyte)ReadUInt8(reader);
					}
				}

				this.parent.GameData.PollutedSquareCount = ReadInt16(reader);
				this.parent.GameData.PollutionEffectLevel = ReadInt16(reader);
				this.parent.GameData.GlobalWarmingCount = ReadInt16(reader);
				this.parent.GameData.GameSettingFlags.Value = ReadInt16(reader);

				//reader.Seek(260, SeekOrigin.Current); // Skip corrupted Land path data
				int[,] landPath = this.parent.UnitGoTo.Arr_db44_LandPath;

				for (int i = 0; i < 20; i++)
				{
					for (int j = 0; j < 13; j++)
					{
						landPath[i, j] = ReadUInt8(reader);
					}
				}

				this.parent.GameData.MaximumTechnologyCount = ReadInt16(reader);
				this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].FutureTechnologyCount = ReadInt16(reader);
				this.parent.GameData.RuleDebugFlags = (RuleDebugFlagEnum)ReadInt16(reader);

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].ScienceTaxRate = ReadInt16(reader);
				}
				
				this.parent.GameData.NextPlayerHistoryRankingTurn = ReadInt16(reader);

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].HistoryRankingScore = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					byte[] buffer = new byte[180];
					reader.Read(buffer, 0, 180);

					for (int j = 0; j < 15; j++)
					{
						for (int k = 0; k < 12; k++)
						{
							this.parent.GameData.Players[i].SpaceshipData[j, k] = (sbyte)buffer[(j * 12) + k];
						}
					}
				}

				this.parent.GameData.SpaceshipFlags = bigGame ? (int)ReadUInt32(reader) : ReadUInt16(reader);
				this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].SpaceshipSuccessRate = ReadInt16(reader);
				this.parent.GameData.AISpaceshipSuccessRate = ReadInt16(reader);

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].SpaceshipETAYear = ReadInt16(reader);
				}

				for (int i = 0; i < 12; i++)
				{
					this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].PalaceLevels[i] = ReadInt16(reader);
				}

				for (int i = 0; i < 12; i++)
				{
					this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].PalaceTypes[i] = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.CityPositions.Length; i++)
				{
					this.parent.GameData.CityPositions[i] = new((sbyte)ReadUInt8(reader), 0);
				}

				for (int i = 0; i < this.parent.GameData.CityPositions.Length; i++)
				{
					this.parent.GameData.CityPositions[i] = new(this.parent.GameData.CityPositions[i].X, (sbyte)ReadUInt8(reader));
				}

				this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].PalaceBuildCount = ReadInt16(reader);
				this.parent.GameData.PeaceTurnCount = ReadInt16(reader);
				this.parent.GameData.AIOpponentCount = ReadInt16(reader);

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].SpaceshipPopulation = ReadInt16(reader);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					this.parent.GameData.Players[i].SpaceshipLaunchYear = ReadInt16(reader);
				}

				this.parent.GameData.PlayerIdentityFlags = ReadInt16(reader);

				reader.Close();

				bSuccess = ValidateLoadedGameData();
			}
			catch (Exception ex)
			{
				// Instruction address 0x0000:0x08a3, size: 5
				this.parent.MenuBoxDialog.ShowDialog(ex.Message, 100, 80);

				bSuccess = false;
			}

			return bSuccess;
		}

		/// <summary>
		/// Here we want to verify the loaded data thoroughly.
		/// We also want to fix any errors that are fixable, otherwise reject data as invalid.
		/// </summary>
		/// <returns></returns>
		private bool ValidateLoadedGameData()
		{
			// Initialize Barbarians and fix the uninitialized data bug.
			// Player 0 is the Barbarian but it is never given a nationality or name.
			// We need to fix that as the game doesn't function properly without this data!
			// NationalityID 0 is the Barbarian entry the nations table already provides.
			this.parent.GameData.Players[0].NationalityID = 0;
			this.parent.GameData.Players[0].Name = this.parent.GameData.Nations[0].Leader;
			this.parent.GameData.Players[0].Nation = this.parent.GameData.Nations[0].Nation;
			this.parent.GameData.Players[0].Nationality = this.parent.GameData.Nations[0].Nationality;

			return true;
		}

		/// <summary>
		/// Reads UInt8 value from a stream
		/// </summary>
		/// <param name="reader"></param>
		/// <returns></returns>
		public static byte ReadUInt8(Stream reader)
		{
			int byte0 = reader.ReadByte();

			if (byte0 >= 0)
			{
				return (byte)byte0;
			}

			return 0;
		}

		/// <summary>
		/// Reads UInt16 value from a Stream
		/// </summary>
		/// <param name="reader"></param>
		/// <returns></returns>
		public static ushort ReadUInt16(Stream reader)
		{
			int byte0 = reader.ReadByte();
			int byte1 = reader.ReadByte();

			if (byte0 >= 0 && byte1 >= 0)
			{
				return (ushort)(byte0 | (byte1 << 8));
			}

			return 0;
		}

		/// <summary>
		/// Reads Int16 value from a stream
		/// </summary>
		/// <param name="reader"></param>
		/// <returns></returns>
		public static short ReadInt16(Stream reader)
		{
			int byte0 = reader.ReadByte();
			int byte1 = reader.ReadByte();

			if (byte0 >= 0 && byte1 >= 0)
			{
				return (short)(byte0 | (byte1 << 8));
			}

			return 0;
		}

		/// <summary>
		/// Reads UInt32 value from a Stream
		/// </summary>
		/// <param name="reader"></param>
		/// <returns></returns>
		public static uint ReadUInt32(Stream reader)
		{
			int byte0 = reader.ReadByte();
			int byte1 = reader.ReadByte();
			int byte2 = reader.ReadByte();
			int byte3 = reader.ReadByte();

			if (byte0 >= 0 && byte1 >= 0 && byte2 >= 0 && byte3 >= 0)
			{
				return (uint)(byte0 | (byte1 << 8) | (byte2 << 16) | (byte3 << 24));
			}

			return 0;
		}

		/// <summary>
		/// Reads a null terminated string from the stream (null character included)
		/// </summary>
		/// <param name="reader">Reading stream</param>
		/// <param name="length">Full string length, including null character</param>
		/// <returns></returns>
		public static string ReadString(Stream reader, int length)
		{
			int len = 0;
			char[] str = new char[length];
			bool end = false;

			for (int i = 0; i < length - 1; i++)
			{
				int ch = reader.ReadByte();

				if (!end && ch >= 0)
				{
					if (ch == 0)
					{
						end = true;
					}
					else
					{
						str[len] = (char)ch;
						len++;
					}
				}
			}

			reader.ReadByte();

			return new string(str, 0, len);
		}

		/// <summary>
		/// Saves the current game data to a file
		/// </summary>
		/// <param name="filename"></param>
		/// <returns></returns>
		public bool SaveGameData(string filename)
		{
			filename = filename.ToUpper();

			//this.CPU.Log.EnterBlock($"F11_0000_08f6_SaveGameData('{filename}')");

			// function body
			bool bSuccess = false;
			string filenameWithoutExtension = Path.GetFileNameWithoutExtension(OpenCiv1Game.GetDOSFileName(filename));

			try
			{
				// write map file
				this.parent.GameData.Map.SaveToPIC($"{OpenCiv1Game.ResourcePath}{filenameWithoutExtension}.MAP", false);

				// write sve file
				FileStream writer = new FileStream($"{OpenCiv1Game.ResourcePath}{filenameWithoutExtension}.SVE", FileMode.Create);
				bool bigGame = this.parent.GameData.IsBigGame;

				if (bigGame)
					writer.Write(BigGameSignature, 0, BigGameSignature.Length);

				WriteInt16(writer, this.parent.GameData.TurnCount);
				WriteInt16(writer, this.parent.GameData.HumanPlayerID);
				WriteInt16(writer, this.parent.GameData.PlayerFlags);
				WriteUInt16(writer, this.parent.GameData.RandomSeed);
				WriteInt16(writer, this.parent.GameData.Year);
				WriteInt16(writer, this.parent.GameData.DifficultyLevel);
				WriteInt16(writer, this.parent.GameData.ActiveCivilizations);
				WriteInt16(writer, this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].ResearchTechnologyID);

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					WriteString(writer, this.parent.GameData.Players[i].Name, 14);
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					WriteString(writer, this.parent.GameData.Players[i].Nation, 12);
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					WriteString(writer, this.parent.GameData.Players[i].Nationality, 11);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].Coins);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].ResearchProgress);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					for (int j = 0; j < this.parent.GameData.Players[i].ActiveUnits.Length; j++)
					{
						WriteInt16(writer, this.parent.GameData.Players[i].ActiveUnits[j]);
					}
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					for (int j = 0; j < this.parent.GameData.Players[i].UnitsInProduction.Length; j++)
					{
						WriteInt16(writer, this.parent.GameData.Players[i].UnitsInProduction[j]);
					}
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].DiscoveredTechnologyCount);
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 5; j++)
					{
						WriteUInt16(writer, this.parent.GameData.Players[i].DiscoveredTechnologyFlags[j]);
					}
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, (short)this.parent.GameData.Players[i].GovernmentType);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					for (int j = 0; j < this.parent.GameData.Players[i].Continents.Length; j++)
					{
						WriteInt16(writer, (short)this.parent.GameData.Players[i].Continents[j].Strategy);
					}
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < this.parent.GameData.PlayerCount; j++)
					{
						WriteUInt16(writer, (ushort)this.parent.GameData.Players[i].Diplomacy[j]);
					}
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].CityCount);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].UnitCount);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].MapCellCount);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].SettlerCount);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].TotalCitySize);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].MilitaryPower);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].Ranking);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].TaxRate);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].Score);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].ContactPlayerCount);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].XStart);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].NationalityID);
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 16; j++)
					{
						WriteInt16(writer, this.parent.GameData.Players[i].Continents[j].Attack);
					}
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 16; j++)
					{
						WriteInt16(writer, this.parent.GameData.Players[i].Continents[j].Defense);
					}
				}
				
				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 16; j++)
					{
						WriteInt16(writer, this.parent.GameData.Players[i].Continents[j].CityCount);
					}
				}

				for (int i = 0; i < 16; i++)
				{
					WriteInt16(writer, this.parent.GameData.Continents[i].Size);
				}

				for (int i = 0; i < 48; i++)
				{
					WriteInt16(writer, 0);
				}

				for (int i = 0; i < 16; i++)
				{
					WriteInt16(writer, this.parent.GameData.Oceans[i].Size);
				}

				for (int i = 0; i < 48; i++)
				{
					WriteInt16(writer, 0);
				}

				for (int i = 0; i < 16; i++)
				{
					WriteInt16(writer, this.parent.GameData.Continents[i].BuildSiteCount);
				}

				for (int i = 0; i < this.parent.GameData.ScoreGraphData.Length; i++)
				{
					writer.WriteByte(this.parent.GameData.ScoreGraphData[i]);
				}

				for (int i = 0; i < this.parent.GameData.PeaceGraphData.Length; i++)
				{
					writer.WriteByte(this.parent.GameData.PeaceGraphData[i]);
				}

				for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
				{
					this.parent.GameData.Cities[i].ToStream(writer);
				}

				for (int i = 0; i < 28; i++)
				{
					this.parent.GameData.Units[i].ToStream(writer);
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 128; j++)
					{
						this.parent.GameData.Players[i].Units[j].ToStream(writer, bigGame);
					}
				}

				for (int i = 0; i < 80; i++)
				{
					for (int j = 0; j < 50; j++)
					{
						if (bigGame)
							WriteUInt16(writer, this.parent.GameData.MapVisibility[i, j]);
						else
							writer.WriteByte((byte)this.parent.GameData.MapVisibility[i, j]);
					}
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 16; j++)
					{
						writer.WriteByte((byte)((sbyte)this.parent.GameData.Players[i].ContinentPolicies[j].UnitRoleType));
					}
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 16; j++)
					{
						writer.WriteByte((byte)((sbyte)this.parent.GameData.Players[i].ContinentPolicies[j].Policy));
					}
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 16; j++)
					{
						writer.WriteByte((byte)this.parent.GameData.Players[i].ContinentPolicies[j].Position.X);
					}
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < 16; j++)
					{
						writer.WriteByte((byte)this.parent.GameData.Players[i].ContinentPolicies[j].Position.Y);
					}
				}

				for (int i = 0; i < this.parent.GameData.TechnologyFirstDiscoveredBy.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.TechnologyFirstDiscoveredBy[i]);
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					for (int j = 0; j < this.parent.GameData.PlayerCount; j++)
					{
						WriteInt16(writer, this.parent.GameData.Players[i].UnitsDestroyed[j]);
					}
				}

				for (int i = 0; i < this.parent.GameData.CityNames.Length; i++)
				{
					WriteString(writer, this.parent.GameData.CityNames[i], 13);
				}

				WriteInt16(writer, this.parent.GameData.ReplayDataLength);
				for (int i = 0; i < this.parent.GameData.ReplayData.Length; i++)
				{
					writer.WriteByte(this.parent.GameData.ReplayData[i]);
				}

				for (int i = 0; i < this.parent.GameData.WonderCityID.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.WonderCityID[i]);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					for (int j = 0; j < this.parent.GameData.Players[i].LostUnits.Length; j++)
					{
						WriteInt16(writer, this.parent.GameData.Players[i].LostUnits[j]);
					}
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					for (int j = 0; j < this.parent.GameData.Players[i].TechnologyAcquiredFrom.Length; j++)
					{
						writer.WriteByte((byte)((sbyte)this.parent.GameData.Players[i].TechnologyAcquiredFrom[j]));
					}
				}

				WriteInt16(writer, this.parent.GameData.PollutedSquareCount);
				WriteInt16(writer, this.parent.GameData.PollutionEffectLevel);
				WriteInt16(writer, this.parent.GameData.GlobalWarmingCount);
				WriteInt16(writer, (short)this.parent.GameData.GameSettingFlags.Value);

				int[,] landPath = this.parent.UnitGoTo.Arr_db44_LandPath;

				for (int i = 0; i < 20; i++)
				{
					for (int j = 0; j < 13; j++)
					{
						writer.WriteByte((byte)landPath[i, j]);
					}
				}

				WriteInt16(writer, this.parent.GameData.MaximumTechnologyCount);
				WriteInt16(writer, this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].FutureTechnologyCount);
				WriteInt16(writer, (short)this.parent.GameData.RuleDebugFlags);

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].ScienceTaxRate);
				}
				
				WriteInt16(writer, this.parent.GameData.NextPlayerHistoryRankingTurn);

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].HistoryRankingScore);
				}

				for (int i = 0; i < this.parent.GameData.PlayerCount; i++)
				{
					byte[] buffer = new byte[180];

					for (int j = 0; j < 15; j++)
					{
						for (int k = 0; k < 12; k++)
						{
							buffer[(j * 12) + k] = (byte)this.parent.GameData.Players[i].SpaceshipData[j, k];
						}
					}

					writer.Write(buffer, 0, 180);
				}

				if (bigGame)
					WriteUInt32(writer, (uint)this.parent.GameData.SpaceshipFlags);
				else
					WriteInt16(writer, (short)this.parent.GameData.SpaceshipFlags);

				WriteInt16(writer, this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].SpaceshipSuccessRate);
				WriteInt16(writer, this.parent.GameData.AISpaceshipSuccessRate);

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].SpaceshipETAYear);
				}

				for (int i = 0; i < 12; i++)
				{
					WriteInt16(writer, (short)this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].PalaceLevels[i]);
				}

				for (int i = 0; i < 12; i++)
				{
					WriteInt16(writer, (short)this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].PalaceTypes[i]);
				}

				for (int i = 0; i < 256; i++)
				{
					writer.WriteByte((byte)((sbyte)this.parent.GameData.CityPositions[i].X));
				}
				for (int i = 0; i < 256; i++)
				{
					writer.WriteByte((byte)((sbyte)this.parent.GameData.CityPositions[i].Y));
				}

				WriteInt16(writer, this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].PalaceBuildCount);
				WriteInt16(writer, this.parent.GameData.PeaceTurnCount);
				WriteInt16(writer, this.parent.GameData.AIOpponentCount);

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].SpaceshipPopulation);
				}

				for (int i = 0; i < this.parent.GameData.Players.Length; i++)
				{
					WriteInt16(writer, this.parent.GameData.Players[i].SpaceshipLaunchYear);
				}

				WriteInt16(writer, this.parent.GameData.PlayerIdentityFlags);

				writer.Close();

				bSuccess = true;
			}
			catch (Exception ex)
			{
				this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox(ex.Message, 4, 64, true, false, true);

				bSuccess = false;
			}

			return bSuccess;
		}

		/// <summary>
		/// Writes UInt16 value to a stream
		/// </summary>
		/// <param name="writer"></param>
		/// <param name="value"></param>
		public static void WriteUInt16(Stream writer, ushort value)
		{
			writer.WriteByte((byte)(value & 0xff));
			writer.WriteByte((byte)((value & 0xff00) >> 8));
		}

		/// <summary>
		/// Writes Int16 value to a stream
		/// </summary>
		/// <param name="writer"></param>
		/// <param name="value"></param>
		public static void WriteInt16(Stream writer, short value)
		{
			writer.WriteByte((byte)((ushort)value & 0xff));
			writer.WriteByte((byte)(((ushort)value & 0xff00) >> 8));
		}

		/// <summary>
		/// Writes UInt32 value to a stream
		/// </summary>
		/// <param name="writer"></param>
		/// <param name="value"></param>
		public static void WriteUInt32(Stream writer, uint value)
		{
			writer.WriteByte((byte)(value & 0xff));
			writer.WriteByte((byte)((value & 0xff00) >> 8));
			writer.WriteByte((byte)((value & 0xff0000) >> 16));
			writer.WriteByte((byte)((value & 0xff000000) >> 24));
		}

		/// <summary>
		/// Writes a null terminated string to a stream. Null character is included in the string length
		/// </summary>
		/// <param name="writer">Writer</param>
		/// <param name="text">String to write</param>
		/// <param name="length">maximum string length including the null character</param>
		public static void WriteString(Stream writer, string text, int length)
		{
			bool end = false;

			for (int i = 0; i < length - 1; i++)
			{
				if (!end && i < text.Length)
				{
					if (text[i] == 0)
					{
						end = true;
						writer.WriteByte(0);
					}
					else
					{
						writer.WriteByte((byte)text[i]);
					}
				}
				else
				{
					writer.WriteByte(0);
				}
			}

			writer.WriteByte(0);
		}
	}
}
