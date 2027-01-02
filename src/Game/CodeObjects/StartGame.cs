using Avalonia.Media;
using OpenCiv1.Graphics;
using System.Diagnostics;

namespace OpenCiv1
{
	public class StartGame
	{
		/// <summary>
		/// The value of Var_dc48_GameEndType when the human has loaded another game: the turn stops, and that game goes on
		/// </summary>
		public const int AnotherGameLoaded = 3;

		private OpenCiv1Game parent;

		public StartGame(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		/// <summary>
		/// Main game entry
		/// </summary>
		public void StartMainGame()
		{
			// this.oCPU.Log.EnterBlock("F0_11a8_0008_Main()");

			// function body

			// Main menu selection
			// 'N' - No sound, 'A' - Sound blaster, 'R' - Roland MIDI board
			this.parent.Var_1a30_SoundDriverType = 'N';

			this.parent.MainIntro.F2_0000_0000_ShowMainGameIntro();

			// Instruction address 0x11a8:0x010b, size: 5
			this.parent.Var_6e92_MouseIconHandle = this.parent.Graphics.LoadIcon("TORCH.PIC");

			// Instruction address 0x11a8:0x0139, size: 5
			this.parent.CommonTools.SetMousePositionAndIcon(0, 0, this.parent.Var_6e92_MouseIconHandle);
			
			// Game type, load, etc. menu
			// And then after menu Intro
			// Instruction address 0x11a8:0x0146, size: 3
			ShowLogoAndMainGameMenu();

			// Start Game menu, level, tribe, name
			if (this.parent.Var_6b32_SelectedGameType == 0 || this.parent.Var_6b32_SelectedGameType == 2 || this.parent.Var_6b32_SelectedGameType == 3)
			{
				// Instruction address 0x11a8:0x08a8, size: 5
				this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "DIFFS.PIC", true);

				this.parent.StartGameMenu.F5_0000_0000_InitNewGameData();
			}

			this.parent.StartGameMenu.F5_0000_1af6_LoadGovernmentImage();

			if (this.parent.Var_6b32_SelectedGameType == 1)
			{
				ShowMapOfLoadedGame();
			}

			this.parent.Var_dc48_GameEndType = 0;

			while (this.parent.Var_dc48_GameEndType == 0)
			{
				// Instruction address 0x11a8:0x0175, size: 5
				this.parent.GameEngine.F0_1238_0092_GameTurn();

				if (this.parent.Var_dc48_GameEndType == AnotherGameLoaded)
				{
					ContinueLoadedGame();
				}
			}
		
			// Instruction address 0x11a8:0x0191, size: 3
			this.parent.CommonTools.PlayTune(0, 0);

			// Instruction address 0x11a8:0x0197, size: 5
			this.parent.CommonTools.CloseSoundEngine();

			// Instruction address 0x11a8:0x019c, size: 5
			this.parent.CommonTools.StopGameMainTimer();

			this.parent.Graphics.FreeResource(this.parent.Var_6e92_MouseIconHandle, "Mouse icon");
		}

		/// <summary>
		/// Shows the map of a game that was loaded, around the place where the human player started
		/// </summary>
		private void ShowMapOfLoadedGame()
		{
			this.parent.Var_d4cc_MapViewX = this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].XStart - OpenCiv1Game.MapViewMiddle;
			this.parent.Var_d75e_MapViewY = 19;

			// (the original shows the middle of the map, which may be far from the player's land)
			City? city = this.parent.GameData.Cities.FirstOrDefault(c => c.Status != CityStatusEnum.Invalid && c.PlayerID == this.parent.GameData.HumanPlayerID);

			if (city != null && this.parent.MapManagement.Renderer != null)
			{
				this.parent.Var_d4cc_MapViewX = city.Position.X - OpenCiv1Game.MapViewMiddle;
				this.parent.Var_d75e_MapViewY = city.Position.Y - 6;
			}

			// Instruction address 0x11a8:0x016a, size: 5
			this.parent.GameEngine.F0_1238_1b44_RedrawMapWithBlankingEffect();
		}

		/// <summary>
		/// Goes on with a game that was loaded while another one was played
		/// </summary>
		private void ContinueLoadedGame()
		{
			this.parent.Var_6b32_SelectedGameType = 1;
			this.parent.GameEngine.ForgetGame();
			this.parent.MapManagement.Renderer?.ForgetMap(this.parent.MapManagement);

			// the units and cities are drawn in the colours of a game with 7 civilizations, or of one with 14
			if (PlayerPalette.Active != this.parent.GameData.IsBigGame)
			{
				this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);
				this.parent.StartGameMenu.F5_0000_1455_LoadBitmaps();
			}

			this.parent.StartGameMenu.F5_0000_1af6_LoadGovernmentImage();
			ShowMapOfLoadedGame();

			this.parent.Var_dc48_GameEndType = 0;
		}

		/// <summary>
		/// Changes between the original game's pictures and the new ones, in the middle of a game
		/// </summary>
		public void ChooseGraphics(bool classic)
		{
			CustomAssets.ClassicGraphics = classic;
			this.parent.GlobalPreferences.ClassicGraphics = classic;
			// kept at once: the browser version has no end at which the preferences are saved
			this.parent.GlobalPreferences.SerializeToJSON(this.parent, OpenCiv1Game.MainPath);

			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);
			this.parent.StartGameMenu.F5_0000_1455_LoadBitmaps();
			this.parent.StartGameMenu.F5_0000_1af6_LoadGovernmentImage();
			this.parent.MapManagement.Renderer?.ForgetMap(this.parent.MapManagement);
			this.parent.GameEngine.F0_1238_1b44_RedrawMapWithBlankingEffect();
		}

		/// <summary>
		/// Shows game logo and main game menu
		/// </summary>
		public void ShowLogoAndMainGameMenu()
		{
			//this.oCPU.Log.EnterBlock("F0_11a8_0486_LogoAndMainGameMenu()");

			// function body
			this.parent.Var_d76a_EarthMap = false;

			// with custom artwork: decode the pictures a new game needs while the player is in the menu
			CustomAssets.Prefetch("SP299.PIC", "DIFFS.PIC", "TER257.PIC", "SP257.PIC");

			while (this.parent.Var_6b32_SelectedGameType == -1)
			{
				// Instruction address 0x11a8:0x04b0, size: 5
				this.parent.Var_6b32_SelectedGameType = this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox(
					" Start a New Game\n Load a Saved Game\n EARTH\n Customize World\n View Hall of Fame\n", 100, CustomAssets.HasReplacement("LOGO.PIC") ? 72 : 140, true, false, true);

				if (this.parent.TitleChanged && this.parent.Var_6b32_SelectedGameType == -1)
				{
					this.parent.TitleChanged = false;
					this.parent.MainIntro.ShowTitle();

					if (this.parent.Var_6e92_MouseIconHandle > 0)
						this.parent.Graphics.FreeResource(this.parent.Var_6e92_MouseIconHandle, "Mouse icon");

					this.parent.Var_6e92_MouseIconHandle = this.parent.Graphics.LoadIcon("TORCH.PIC");
					this.parent.CommonTools.SetMousePositionAndIcon(0, 0, this.parent.Var_6e92_MouseIconHandle);
					continue;
				}

				int timerValue = 0;
				do
				{
					// Instruction address 0x11a8:0x04c2, size: 5
					timerValue = this.parent.CommonTools.SoundEngineTimer();

					if (timerValue <= 5269) break;

					timerValue -= 5269;
					timerValue %= 288;
				}
				while (timerValue != 0);

				// Instruction address 0x11a8:0x04e1, size: 3
				this.parent.CommonTools.PlayTune(1, 0);

				switch (this.parent.Var_6b32_SelectedGameType)
				{
					case 0:
						this.parent.Var_7ef6_PlanetLandMass = 1;
						this.parent.Var_7ef8_PlanetTemperature = 1;
						this.parent.Var_7efa_PlanetClimate = 1;
						this.parent.Var_7efc_PlanetAge = 1;

						// Intro...
						this.parent.MapInitAndIntro.StartNewMap();

						this.parent.Var_aa_Screen0_Rectangle.ScreenID = 0;

						// Instruction address 0x11a8:0x053e, size: 5
						this.parent.Graphics.F0_VGA_06b7_DrawScreenToScreen0WithEffect(0);

						// Instruction address 0x11a8:0x054e, size: 5
						this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "SP299.PIC", false);

						// Instruction address 0x11a8:0x0576, size: 5
						this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 160, 50, 160, 150, this.parent.Var_19e8_Screen2_Rectangle, 160, 50);
						break;

					case 1:
						if (this.parent.LoadAndSave.ShowLoadGameDialog() == -1)
						{
							this.parent.Var_6b32_SelectedGameType = -1;
						}
						else
						{
							// Instruction address 0x11a8:0x07e4, size: 5
							this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 7);
						}
						break;

					case 2:
						this.parent.Var_d76a_EarthMap = true;

						this.parent.MapInitAndIntro.StartNewMap();

						this.parent.Var_aa_Screen0_Rectangle.ScreenID = 0;

						// Instruction address 0x11a8:0x07af, size: 5
						this.parent.Graphics.F0_VGA_06b7_DrawScreenToScreen0WithEffect(0);

						// Instruction address 0x11a8:0x054e, size: 5
						this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "SP299.PIC", false);

						// Instruction address 0x11a8:0x0576, size: 5
						this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 160, 50, 160, 150, this.parent.Var_19e8_Screen2_Rectangle, 160, 50);

						break;

					case 3:
						// Instruction address 0x11a8:0x05b6, size: 5
						this.parent.CommonTools.TransformPaletteToColor(5, Color.FromRgb(0, 0, 0));

						// Instruction address 0x11a8:0x05d1, size: 5
						this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);

						// Instruction address 0x11a8:0x05e1, size: 5
						this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "CUSTOM.PIC", true);

						// Instruction address 0x11a8:0x0611, size: 5
						this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);

						this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = 1;
						this.parent.Var_7ef6_PlanetLandMass = -1;

						while (this.parent.Var_7ef6_PlanetLandMass == -1)
						{
							// Instruction address 0x11a8:0x064f, size: 5
							this.parent.Var_7ef6_PlanetLandMass = this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox("LAND MASS:\n Small\n Normal\n Large\n", 200, 1, false, true, true);

							if (this.parent.Var_7ef6_PlanetLandMass != -1 && this.parent.Var_2f9c_MenuBoxHelpRequested)
							{
								this.parent.Help.F4_0000_0000_DisplayHelpContent("Land");

								this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = this.parent.Var_7ef6_PlanetLandMass;
								this.parent.Var_7ef6_PlanetLandMass = -1;
							}
						}

						this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = 1;
						this.parent.Var_7ef8_PlanetTemperature = -1;

						while (this.parent.Var_7ef8_PlanetTemperature == -1)
						{
							// Instruction address 0x11a8:0x06ac, size: 5
							this.parent.Var_7ef8_PlanetTemperature = this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox("TEMPERATURE:\n Cool\n Temperate\n Warm\n", 200, 51, false, true, true);

							if (this.parent.Var_7ef8_PlanetTemperature != -1 && this.parent.Var_2f9c_MenuBoxHelpRequested)
							{
								this.parent.Help.F4_0000_0000_DisplayHelpContent("Temperature");

								this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = this.parent.Var_7ef8_PlanetTemperature;
								this.parent.Var_7ef8_PlanetTemperature = -1;
							}
						}

						this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = 1;
						this.parent.Var_7efa_PlanetClimate = -1;

						while (this.parent.Var_7efa_PlanetClimate == -1)
						{
							// Instruction address 0x11a8:0x0709, size: 5
							this.parent.Var_7efa_PlanetClimate = this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox("CLIMATE:\n Arid\n Normal\n Wet\n", 200, 101, false, true, true);

							if (this.parent.Var_7efa_PlanetClimate != -1 && this.parent.Var_2f9c_MenuBoxHelpRequested)
							{
								this.parent.Help.F4_0000_0000_DisplayHelpContent("Climate");

								this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = this.parent.Var_7efa_PlanetClimate;
								this.parent.Var_7efa_PlanetClimate = -1;
							}
						}

						this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = 1;
						this.parent.Var_7efc_PlanetAge = -1;

						while (this.parent.Var_7efc_PlanetAge == -1)
						{
							// Instruction address 0x11a8:0x0766, size: 5
							this.parent.Var_7efc_PlanetAge = this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox("AGE:\n 3 billion years\n 4 billion years\n 5 billion years\n", 200, 151, false, true, true);

							if (this.parent.Var_7efc_PlanetAge != -1 && this.parent.Var_2f9c_MenuBoxHelpRequested)
							{
								this.parent.Help.F4_0000_0000_DisplayHelpContent("Age");

								this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = this.parent.Var_7efc_PlanetAge;
								this.parent.Var_7efc_PlanetAge = -1;
							}
						}

						// Intro...
						this.parent.MapInitAndIntro.StartNewMap();

						this.parent.Var_aa_Screen0_Rectangle.ScreenID = 0;

						// Instruction address 0x11a8:0x053e, size: 5
						this.parent.Graphics.F0_VGA_06b7_DrawScreenToScreen0WithEffect(0);

						// Instruction address 0x11a8:0x054e, size: 5
						this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(1, 0, 0, "SP299.PIC", false);

						// Instruction address 0x11a8:0x0576, size: 5
						this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 160, 50, 160, 150, this.parent.Var_19e8_Screen2_Rectangle, 160, 50);

						break;

					case 4:
						this.parent.HallOfFame.F3_0000_002b_ReadHallOfFameFromFile();

						this.parent.HallOfFame.F3_0000_00d7_ShowHallOfFameWindow(-1);

						this.parent.Var_6b32_SelectedGameType = -1;
						break;

					default:
						this.parent.Var_6b32_SelectedGameType = -1;
						break;
				}
			}

			this.parent.StartGameMenu.F5_0000_1455_LoadBitmaps();

			this.parent.Var_2f98_PatternAvailable = true;

			if (this.parent.Var_6b32_SelectedGameType == 0 || this.parent.Var_6b32_SelectedGameType == 2 || this.parent.Var_6b32_SelectedGameType == 3)
			{
				// Instruction address 0x11a8:0x0840, size: 5
				this.parent.CommonTools.TransformPaletteToColor(5, Color.FromRgb(0, 0, 0));
			}

			// Instruction address 0x11a8:0x085b, size: 5
			this.parent.DrawTools.FillRectangle(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, 0);

			// Instruction address 0x11a8:0x0867, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0, "SP257.PIC", true);

			// Instruction address 0x11a8:0x086f, size: 5
			this.parent.CommonTools.AddDefaultPaletteCycleSlots();
		}
	}
}
