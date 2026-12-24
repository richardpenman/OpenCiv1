using Avalonia.Media;
using IRB.Collections.Generic;
using IRB.RNG;
using OpenCiv1.Graphics;

namespace OpenCiv1
{
	public class CommonTools
	{
		private OpenCiv1Game parent;
		private GDriver graphics;

		private bool inTimer = false;
		private volatile Thread? timerThread = null;

		/// <summary>
		/// The game timer's ticks a second: the original programs the PC's timer to tick once for each frame of the VGA
		/// screen, 70 a second, and its animations, colour cycles and fades count those ticks
		/// </summary>
		public const int TicksPerSecond = 70;

		private BDictionary<int, PaletteCycleSlot> paletteCycleSlots = new BDictionary<int, PaletteCycleSlot>();

		private bool transformFlag = false;

		/// <summary>True while the palette fades from one set of colours to another.</summary>
		public bool PaletteFading => this.transformFlag;
		private int transformValue = 0;
		private int transformCount = 0;
		private TransformColor[] transformColors = new TransformColor[0];
		private bool paletteCycleEnabled = false;

		public CommonTools(OpenCiv1Game parent)
		{
			this.parent = parent;
			this.graphics = parent.Graphics;

			TestProbe.PaletteFading = () => this.transformFlag;
		}

		/// <summary>
		/// Randomizes a default Random Number Generator
		/// </summary>
		public void RandomizeRNG()
		{
			// function body
			this.parent.GameData.RandomSeed = (ushort)(System.Environment.TickCount & 0x7fff);

			// a fixed seed (for tests: the same inputs then give the same game)
			if (ushort.TryParse(Environment.GetEnvironmentVariable("OPENCIV1_SEED"), out ushort seed))
			{
				this.parent.GameData.RandomSeed = (ushort)(seed & 0x7fff);
			}
			this.parent.GameRNG = new MT19937(this.parent.GameData.RandomSeed);
		}

		/// <summary>
		/// Initializes main game timer
		/// </summary>
		public void StartGameMainTimer()
		{
			//this.oCPU.Log.EnterBlock("F0_1000_0000_InitializeTimer()");

			// function body
			// a thread of its own calls the timer function (in the browser, WebAssembly with threads, .NET's timers can fail;
			// elsewhere a timer's period is rounded to the system's, 15.6 ms on Windows)
			if (this.timerThread == null)
			{
				this.timerThread = new Thread(() =>
				{
					// a sleep can last longer than asked when the machine is busy: catch up with the real time, so the
					// game's clock (blinking, animations, waits) keeps its pace
					System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
					long ticks = 0;

					while (this.timerThread == Thread.CurrentThread)
					{
						Thread.Sleep(5);

						long due = clock.ElapsedMilliseconds * TicksPerSecond / 1000;

						if (due - ticks > 25)
						{
							// after a long stall, don't rush through it
							ticks = due - 25;
						}

						for (; ticks < due; ticks++)
						{
							MainGameTimer(null);
						}
					}
				})
				{
					Name = "Game timer",
					IsBackground = true
				};
				this.timerThread.Start();
			}
		}

		/// <summary>
		/// Stops main game timer
		/// </summary>
		public void StopGameMainTimer()
		{
			//this.oCPU.Log.EnterBlock("F0_1000_0051_InitTimer()");

			// function body
			this.timerThread = null;
		}

		/// <summary>
		/// Timer function, called TicksPerSecond times a second
		/// </summary>
		private void MainGameTimer(object? state)
		{
			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				this.inTimer = true;

				if (this.transformFlag)
				{
					// Instruction address 0x1000:0x0349, size: 5
					TransformPaletteTimer();
				}
				else
				{
					// Instruction address 0x1000:0x034e, size: 5
					CyclePaletteTimer();
				}

				this.parent.Var_5c_TickCount++;

				// sound driver call
				// Instruction address 0x1000:0x01e7, size: 5
				SoundWorkerTimer();

				this.inTimer = false;
			}
		}

		/// <summary>
		/// Whether a running palette cycle changes this colour as time passes (as the water's, on the map)
		/// </summary>
		public bool IsPaletteColorCycling(int colorIndex)
		{
			for (int i = 0; i < this.paletteCycleSlots.Count; i++)
			{
				PaletteCycleSlot slot = this.paletteCycleSlots[i].Value;

				if (slot.Active && colorIndex >= slot.StartPosition && colorIndex < slot.StartPosition + slot.Palette.Length)
					return true;
			}

			return false;
		}

		/// <summary>
		/// The colour a cycling palette colour has before its cycle moves on (for tests: the same however fast the game runs)
		/// </summary>
		/// <param name="colorIndex"></param>
		/// <param name="color"></param>
		/// <returns>Whether the colour is cycling</returns>
		public bool TryGetPaletteCycleStartColor(int colorIndex, out Color color)
		{
			for (int i = 0; i < this.paletteCycleSlots.Count; i++)
			{
				PaletteCycleSlot slot = this.paletteCycleSlots[i].Value;

				if (slot.Active && colorIndex >= slot.StartPosition && colorIndex < slot.StartPosition + slot.Palette.Length)
				{
					color = slot.Palette[colorIndex - slot.StartPosition];

					return true;
				}
			}

			color = default;

			return false;
		}

		/// <summary>
		/// Processes palette cycles and updates current palette
		/// </summary>
		/// <exception cref="Exception"></exception>
		public void CyclePaletteTimer()
		{
			for (int i = 0; i < this.paletteCycleSlots.Count; i++)
			{
				PaletteCycleSlot slot = this.paletteCycleSlots[i].Value;

				if (slot.Active)
				{
					slot.SpeedCount++;

					if (slot.SpeedCount > slot.Speed)
					{
						slot.SpeedCount = 0;
						slot.CurrentPosition = (slot.CurrentPosition + 1) % slot.Palette.Length;

						for (int j = 0; j < slot.Palette.Length; j++)
						{
							int index = (slot.CurrentPosition + j) % slot.Palette.Length;

							this.graphics.SetPaletteColor((byte)(slot.StartPosition + index), slot.Palette[j]);
						}
					}
				}
			}
		}

		/// <summary>
		/// ?
		/// </summary>
		/// <exception cref="Exception"></exception>
		public void TransformPaletteTimer()
		{
			if (this.transformFlag)
			{
				this.transformCount++;

				for (int i = 0; i < this.transformColors.Length; i++)
				{
					this.graphics.SetPaletteColor((byte)i, this.transformColors[i].GetNextColor(this.transformCount).ToColor());
				}

				if (this.transformCount >= this.transformValue)
				{
					for (int i = 0; i < this.transformColors.Length; i++)
					{
						this.graphics.SetPaletteColor((byte)i, this.transformColors[i].ToHSV.ToColor());
					}

					this.transformFlag = false;
				}
			}
		}

		/// <summary>
		/// Reset timer count
		/// </summary>
		/// <returns></returns>
		public void ResetWaitTimer()
		{
			// function body
			this.parent.Var_5c_TickCount = 0;
		}

		/// <summary>
		/// Returns the timer value
		/// </summary>
		/// <returns></returns>
		public int GetTimerValue()
		{
			// (a loop that waits on the timer shows frames too: recorded for tests)
			TestProbe.RecordFrame(this.parent);

			Thread.Sleep(1);

			return this.parent.Var_5c_TickCount;
		}
		
		/// <summary>
		/// Waits for specified number of main timer ticks
		/// </summary>
		/// <param name="waitTime"></param>
		public void WaitTimer(double waitTime)
		{
			if (this.parent.BotsOnly)
				return;

			//this.oCPU.Log.EnterBlock($"F0_1182_0134_WaitTime({waitTime})");

			TestProbe.RecordFrame(this.parent);

			ResetWaitTimer();

			// waitTime ticks of the game timer (the original's: a frame of the VGA screen each)
			int sleepTime = (int)Math.Ceiling(Math.Max(waitTime * 1000 / TicksPerSecond, 1));

			Thread.Sleep(sleepTime);

			/*waitTime = (short)(Math.Ceiling(0.6 * waitTime));

			while (this.oParent.Var_5c_TickCount < waitTime)
			{
				Thread.Sleep(1);
			}//*/
		}

		/// <summary>
		/// Loads and applies the default color palette
		/// </summary>
		public void LoadAndApplyDefaultColorPalette()
		{
			//this.CPU.Log.EnterBlock("F0_1238_1beb()");

			// function body
			// Instruction address 0x1238:0x1bfc, size: 5
			StopPaletteCycleSlots();

			// Combine two palettes

			GovernmentTypeEnum governmentType = this.parent.GameData.Players[this.parent.GameData.HumanPlayerID].GovernmentType;

			/*
			// Instruction address 0x1238:0x1c52, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0,
				$"BACK{('0' + (char)((governmentType == GovernmentTypeEnum.Communist) ? 3 : (int)governmentType / 2))}" +
					$"{(this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(this.parent.GameData.HumanPlayerID, TechnologyAdvanceEnum.Invention) ? 'M' : 'A')}.PAL", 0xc1d6);

			// Instruction address 0x1238:0x1c62, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0, "SP256.PAL", 0xc5be);

			// Instruction address 0x1238:0x1c76, size: 5
			this.parent.CAPI.memcpy(0xc744, 0xc35c, 384); // 384 / 3 = 128; 0xc35c - 0xc1d6 = 0x186 (390); 390 - 6 = 384 / 3 = 128

			// Instruction address 0x1238:0x1c86, size: 5
			this.parent.CommonTools.TransformPalette(5, 0xc5be);*/

			byte[] palette;

			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0,
				$"BACK{(char)((int)'0' + ((governmentType == GovernmentTypeEnum.Communist) ? 3 : (int)governmentType / 2))}" +
					$"{(this.parent.GameEngine.F0_1ade_22b5_PlayerHasTechnology(this.parent.GameData.HumanPlayerID, TechnologyAdvanceEnum.Invention) &&
						governmentType != GovernmentTypeEnum.Communist ? 'M' : 'A')}.PAL", out palette);

			byte[] palette1;

			// Instruction address 0x1238:0x1c62, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0, "SP256.PAL", out palette1);

			for (int i = 6; i < 6 + (128 * 3); i++)
			{
				palette[i] = palette1[i];
			}

			// Instruction address 0x1238:0x1c86, size: 5
			this.parent.CommonTools.TransformPalette(5, palette);

			// Instruction address 0x1238:0x1c8e, size: 5
			StartPaletteCycleSlots();
		}

		/// <summary>
		/// Reads the palette from file and applies it to screen 0
		/// </summary>
		/// <param name="filenamePtr"></param>
		public void ReadAndSetPalette(string filename)
		{
			//this.oCPU.Log.EnterBlock($"F0_2dc4_047d_ReadAndSetPalette(0x{filename:x4})");

			// function body
			byte[] palette;

			// Instruction address 0x2dc4:0x0492, size: 5
			this.parent.ImageTools.F0_2fa1_01a2_LoadBitmapOrPalette(-1, 0, 0, filename, out palette);

			// 0xbdf4 - 0xbdee = 6

			for (int i = 0; i < 48; i++)
			{
				palette[6 + i] = this.parent.Var_6b34[i];
			}

			// Instruction address 0x2dc4:0x04b9, size: 5
			this.parent.Graphics.F0_VGA_0162_SetColorsFromColorStruct(palette);

			// Instruction address 0x2dc4:0x04d2, size: 3
			this.parent.Graphics.SetPaletteColor(45, GBitmap.Color18ToColor(51, 39, 25));
		}

		/// <summary>
		/// Adds a default palette cycle slots
		/// </summary>
		public void AddDefaultPaletteCycleSlots()
		{
			//this.oCPU.Log.EnterBlock("F0_2dc4_05dd()");

			// function body
			// Instruction address 0x2dc4:0x05ed, size: 5
			this.parent.CommonTools.AddPaletteCycleSlot(1, 15, 96, 103);

			// Instruction address 0x2dc4:0x0605, size: 5
			this.parent.CommonTools.AddPaletteCycleSlot(2, 15, 104, 111);

			// Instruction address 0x2dc4:0x061d, size: 5
			this.parent.CommonTools.AddPaletteCycleSlot(3, 15, 112, 127);
		}

		/// <summary>
		/// Starts default palette cycle slots
		/// </summary>
		public void StartPaletteCycleSlots()
		{
			// function body
			if (!this.paletteCycleEnabled)
			{
				// Instruction address 0x2dc4:0x0638, size: 5
				this.parent.CommonTools.StartPaletteCycleSlot(1);

				// Instruction address 0x2dc4:0x0644, size: 5
				this.parent.CommonTools.StartPaletteCycleSlot(2);

				// Instruction address 0x2dc4:0x0650, size: 5
				this.parent.CommonTools.StartPaletteCycleSlot(3);
			}

			this.paletteCycleEnabled = true;
		}

		/// <summary>
		/// Stops default palette cycle slots
		/// </summary>
		public void StopPaletteCycleSlots()
		{
			//this.oCPU.Log.EnterBlock("F0_2dc4_065f()");

			// function body
			if (this.paletteCycleEnabled)
			{
				// Instruction address 0x2dc4:0x0671, size: 5
				this.parent.CommonTools.StopPaletteCycleSlot(1);

				// Instruction address 0x2dc4:0x067d, size: 5
				this.parent.CommonTools.StopPaletteCycleSlot(2);

				// Instruction address 0x2dc4:0x0689, size: 5
				this.parent.CommonTools.StopPaletteCycleSlot(3);
			}

			this.paletteCycleEnabled = false;
		}

		/// <summary>
		/// Adds a new palette cycle slot
		/// </summary>
		/// <param name="index"></param>
		/// <param name="speed"></param>
		/// <param name="fromColorIndex"></param>
		/// <param name="toColorIndex"></param>
		/// <exception cref="Exception"></exception>
		public void AddPaletteCycleSlot(int index, int speed, byte fromColorIndex, byte toColorIndex)
		{
			//this.oCPU.Log.EnterBlock($"F0_1000_0382_AddPaletteCycleSlot({index}, {speed}, {fromColorIndex}, {toColorIndex})");

			if (index < 0 || index > 8)
				throw new ArgumentOutOfRangeException("Argument index is out of range");

			if (fromColorIndex > toColorIndex)
				throw new ArgumentOutOfRangeException("Argument fromColorIndex is greater than toColorIndex");

			while (this.inTimer)
			{
				Thread.Sleep(1);
			}

			// function body
			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				if (this.paletteCycleSlots.ContainsKey(index))
				{
					// restore old slot palette
					PaletteCycleSlot oldSlot = this.paletteCycleSlots.GetValueByKey(index);
					
					if (oldSlot.Active)
					{
						for (int i = 0; i < oldSlot.Palette.Length; i++)
						{
							this.graphics.SetPaletteColor((byte)(oldSlot.StartPosition + i), oldSlot.Palette[i]);
						}
					}

					// prepare new slot
					Color[] palette = new Color[(toColorIndex - fromColorIndex) + 1];
					for (int i = 0; i < palette.Length; i++)
					{
						palette[i] = this.graphics.GetPaletteColor((byte)(fromColorIndex + i));
					}

					PaletteCycleSlot newSlot = new PaletteCycleSlot(speed, fromColorIndex, palette);
					//newSlot.Active = oldSlot.Active;

					this.paletteCycleSlots.SetValueByKey(index, newSlot);
				}
				else
				{
					Color[] palette = new Color[(toColorIndex - fromColorIndex) + 1];
					for (int i = 0; i < palette.Length; i++)
					{
						palette[i] = this.graphics.GetPaletteColor((byte)(fromColorIndex + i));
					}

					PaletteCycleSlot slot = new PaletteCycleSlot(speed, fromColorIndex, palette);

					this.paletteCycleSlots.Add(index, slot);
				}
			}
		}

		/// <summary>
		/// Starts referenced palette cycle slot
		/// </summary>
		/// <param name="index"></param>
		public void StartPaletteCycleSlot(int index)
		{
			//this.oCPU.Log.EnterBlock($"F0_1000_03fa_StartPaletteCycleSlot({index})");

			// function body
			if (this.paletteCycleSlots.ContainsKey(index))
			{
				while (this.inTimer)
				{
					Thread.Sleep(1);
				}

				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					this.paletteCycleSlots.GetValueByKey(index).Active = true;
				}
			}
			else
			{
				//throw new Exception($"Attempt to start undefined PaletteCycleSlot({index})");
			}
		}

		/// <summary>
		/// Stops referenced palette cycle slot
		/// </summary>
		/// <param name="index"></param>
		public void StopPaletteCycleSlot(int index)
		{
			//this.oCPU.Log.EnterBlock($"F0_1000_042b_StopPaletteCycleSlot({index})");

			// function body
			if (this.paletteCycleSlots.ContainsKey(index))
			{
				while (this.inTimer)
				{
					Thread.Sleep(1);
				}

				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					PaletteCycleSlot slot = this.paletteCycleSlots.GetValueByKey(index);

					if (slot.Active)
					{
						for (int i = 0; i < slot.Palette.Length; i++)
						{
							this.graphics.SetPaletteColor((byte)(slot.StartPosition + i), slot.Palette[i]);
						}
					}

					slot.Active = false;
				}
			}
		}

		/// <summary>
		/// Transform current palette to another palette
		/// </summary>
		/// <param name="speed"></param>
		/// <param name="palettePtr"></param>
		public void TransformPalette(int speed, byte[] palette)
		{
			//this.oCPU.Log.EnterBlock($"F0_1000_04aa_TransformPalette({speed}, 0x{palettePtr:x4})");

			// function body
			if (this.parent.GlobalPreferences.Debug.FastMode)
			{
				this.parent.Graphics.SetColorsFromColorStruct(palette);
			}
			else
			{
				int position = 0;

				if (speed < 1 || speed > 50)
					throw new ArgumentOutOfRangeException("The argument speed is out of range");

				this.transformColors = new TransformColor[256];
				position += 6;

				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					while (this.inTimer)
					{
						Thread.Sleep(1);
					}

					this.transformValue = speed * 10;
					this.transformCount = 0;

					for (int i = 0; i < 256; i++)
					{
						HSVColor from = HSVColor.FromColor(this.graphics.GetPaletteColor((byte)i));
						HSVColor to = HSVColor.FromColor(GBitmap.Color18ToColor(palette[position], palette[position + 1], palette[position + 2]));

						this.transformColors[i] = new TransformColor(from, to, this.transformValue);

						position += 3;
					}

					this.transformFlag = true;
				}

				while (this.transformFlag)
				{
					Thread.Sleep(1);
				}
			}
		}

		/// <summary>
		/// Transform entire palette to one color
		/// </summary>
		/// <param name="speed"></param>
		/// <param name="color"></param>
		public void TransformPaletteToColor(int speed, Color color)
		{
			//this.oCPU.Log.EnterBlock($"F0_1000_04d4_TransformPaletteToColor({speed}, {color})");

			// function body
			if (this.parent.GlobalPreferences.Debug.FastMode)
			{
				for (int i = 0; i < 256; i++)
				{
					this.parent.Graphics.SetPaletteColor((byte)i, color);
				}
			}
			else
			{
				HSVColor to = HSVColor.FromColor(color);
				this.transformColors = new TransformColor[256];

				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					while (this.inTimer)
					{
						Thread.Sleep(1);
					}

					this.transformValue = speed * 10;
					this.transformCount = 0;

					for (int i = 0; i < 256; i++)
					{
						HSVColor from = HSVColor.FromColor(this.graphics.GetPaletteColor((byte)i));

						this.transformColors[i] = new TransformColor(from, to, this.transformValue);
					}

					this.transformFlag = true;
				}

				while (this.transformFlag)
				{
					Thread.Sleep(1);
				}
			}
		}

		/// <summary>
		/// Init sound engine
		/// </summary>
		public void InitSoundEngine()
		{
			//this.oCPU.Log.EnterBlock("Sound overlay 'F0_1000_0a2b_InitSound'");

			// Instruction address 0x1000:0x0a2b, size: 5
			this.parent.Sound.F0_0000_0048_InitSound();
			//this.oCPU.Log.ExitBlock("Sound overlay 'F0_1000_0a2b_InitSound'");
		}

		/// <summary>
		/// Play the selected music or effect
		/// </summary>
		/// <param name="tune"></param>
		/// <param name="param2"></param>
		public void PlayTune(short tune, ushort param2)
		{
			if (this.parent.GameData.GameSettingFlags.Sound)
			{
				// Instruction address 0x1000:0x0a32, size: 5
				this.parent.Sound.F0_0000_0062_PlayTune(tune, param2);
			}
		}

		/// <summary>
		/// Dispose of sound engine
		/// </summary>
		/// <returns></returns>
		public void CloseSoundEngine()
		{
			//this.oCPU.Log.EnterBlock("Sound overlay 'F0_1000_0a39_CloseSound'");

			// Instruction address 0x1000:0x0a39, size: 5
			this.parent.Sound.F0_0000_006a_CloseSound();
			//this.oCPU.Log.ExitBlock("Sound overlay 'F0_1000_0a39_CloseSound'");
		}

		/// <summary>
		/// Refreshes the sound engine status
		/// </summary>
		/// <returns></returns>
		public int SoundWorkerTimer()
		{
			//this.oCPU.Log.EnterBlock("Sound overlay 'F0_1000_0a40_SoundWorker'");

			// Instruction address 0x1000:0x0a40, size: 5
			return this.parent.Sound.F0_0000_0055_SoundWorker();
		}

		/// <summary>
		/// Refreshes the fast sound engine status
		/// </summary>
		public void FastSoundWorkerTimer()
		{
			//this.oCPU.Log.EnterBlock("Sound overlay 'F0_1000_0a47_FastSoundWorker'");

			// function body
			// Instruction address 0x1000:0x0a47, size: 5
			this.parent.Sound.F0_0000_005c_FastSoundWorker();
			//this.oCPU.Log.ExitBlock("Sound overlay 'F0_1000_0a47_FastSoundWorker'");
		}

		/// <summary>
		/// Advances the sound engine timer
		/// </summary>
		/// <returns></returns>
		public int SoundEngineTimer()
		{
			//this.oCPU.Log.EnterBlock("Sound overlay 'F0_1000_0a4e_SoundTimer'");

			// Instruction address 0x1000:0x0a4e, size: 5
			return this.parent.Sound.F0_0000_005d_SoundTimer();
		}

		/// <summary>
		/// Sets the mouse position and icon
		/// </summary>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <param name="bitmapPtr"></param>
		public void SetMousePositionAndIcon(int x, int y, int bitmapPtr)
		{
			//this.oCPU.Log.EnterBlock($"F0_1000_1697({x}, {y}, {bitmapPtr})");

			// function body
			this.parent.Var_5878_MouseIconXOffset = x;
			this.parent.Var_587a_MouseIconYOffset = y;
			this.parent.Var_5876_MouseIcon = bitmapPtr;
		}

		/// <summary>
		/// Clear keyboard and mouse events and ensure no mouse button is pressed
		/// </summary>
		public void ClearKeyboardAndMouseEvents()
		{
			while (this.parent.kbhit() != 0)
			{
				this.parent.CommonTools.GetNavigationKey();
			}

			this.parent.ClearMouseEventsAndEnsureNoMouseButtonIsPressed();
		}

		/// <summary>
		/// Clear keyboard events and ensure no mouse button is pressed
		/// </summary>
		public void ClearKeyboardEventsAndEnsureNoMouseButtonIsPressed()
		{
			while (this.parent.kbhit() != 0)
			{
				this.parent.CommonTools.GetNavigationKey();
			}

			while (this.parent.GetMouseEvent().Buttons != MouseButtonsEnum.None) { Thread.Sleep(1); }
		}

		/// <summary>
		/// Check and adjusts value to given range
		/// </summary>
		/// <param name="value"></param>
		/// <param name="minValue"></param>
		/// <param name="maxValue"></param>
		/// <returns></returns>
		/// <exception cref="Exception"></exception>
		public int CheckValueRange(int value, int minValue, int maxValue)
		{
			// function body
			if (minValue > maxValue)
			{
				// do nothing, just return minimum value
				//this.parent.Log.WriteLine($"CheckValueRange({value}, {minValue}, {maxValue}), Minimum value is greater than maximum value.");
				//return minValue;
				throw new Exception("Minimum value is greater than maximum value");
			}

			return Math.Min(Math.Max(value, minValue), maxValue);
		}

		/// <summary>
		/// Get navigation key
		/// </summary>
		/// <returns></returns>
		public int GetNavigationKey()
		{
			//this.oCPU.Log.EnterBlock("F0_2d05_0ac9_GetNavigationKey()");

			// function body
			// Instruction address 0x2d05:0x0acf, size: 5
			return this.parent.getch();
		}
	}
}
