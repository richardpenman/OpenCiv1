using OpenCiv1.Graphics;
using OpenCiv1.UI;

namespace OpenCiv1
{
	public class MenuBoxDialog
	{
		private OpenCiv1Game parent;

		private string[] Array_2fa6 = { "Spies report:", "Diplomats report:", "Travelers report:", "Defense Minister reports:", "Domestic Advisor reports:", "Foreign Minister reports:", "Science Advisor reports:" };

		public MenuBoxDialog(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		/// <summary>
		/// Shows message box. Size of message box is determined by its text contents.
		/// Text can be formatted to show a list of options for the player to choose from.
		/// Each option should take a single line and start with one or multiple spaces.
		/// Option lines shouldn't be mixed with non-option lines in order for selection to render properly.
		/// Value at address 0xb276 (ushort) can be used as a bit mask indicating disabled options.
		/// </summary>
		/// <param name="text">Text message</param>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns>Index of selected option or -1 if no options provided</returns>
		public int ShowDialog(string text, int x, int y)
		{
			if (this.parent.BotsOnly)
				return this.parent.Seat?.Dialog(text) ?? 0;

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 0, 320, 200, this.parent.Var_19d4_Screen1_Rectangle, 0, 0);

			int dialogResult = this.parent.MenuBoxDialog.F0_2d05_0031_ShowMenuBox(text, x, y, true, false, true);

			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 0, 320, 200, this.parent.Var_aa_Screen0_Rectangle, 0, 0);

			return dialogResult;
		}

		/// <summary>
		/// Shows customized MenuBox
		/// </summary>
		/// <param name="stringPtr"></param>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <param name="windowFrame"></param>
		/// <param name="helpOption"></param>
		/// <param name="emptyKeyboardAndMouse"></param>
		/// <returns></returns>
		public int F0_2d05_0031_ShowMenuBox(string menuString, int x, int y, bool windowFrame, bool helpOption, bool emptyKeyboardAndMouse)
		{
			if (this.parent.BotsOnly)
				return this.parent.Seat?.Dialog(menuString) ?? 0;

			string outerMenu = TestProbe.Menu;
			TestProbe.Menu = menuString;

			try
			{
				return ShowMenuBox(menuString, x, y, windowFrame, helpOption, emptyKeyboardAndMouse);
			}
			finally
			{
				TestProbe.Menu = outerMenu;
			}
		}

		private int ShowMenuBox(string menuString, int x, int y, bool windowFrame, bool helpOption, bool emptyKeyboardAndMouse)
		{
			//this.oCPU.Log.EnterBlock($"F0_2d05_0031_ShowMenuBox(0x{stringPtr:x4}, {x}, {y}, {emptyKeyboardAndMouse})");

			if (windowFrame && this.parent.Var_2f9e_MessageBoxStyle != MenuBoxReportTypeEnum.None)
			{
				// Instruction address 0x2d05:0x0621, size: 5
				menuString = $"{Array_2fa6[(int)this.parent.Var_2f9e_MessageBoxStyle]}\n{menuString}";

				// as the original: a report's text starts near x, as any box's, with its picture to the left of it, so the box
				// starts 42 pixels left of x and 8 pixels above y
				x = Math.Max(0, x - 42);
				y = Math.Max(0, y - 8);
			}

			// We want to remove empty entries, because they shouldn't be in the list
			string[] menuItems = menuString.TrimEnd().Split("\n" , StringSplitOptions.RemoveEmptyEntries);

			#region Print debug data
			/*Debug.WriteLine($"\"{menuString}\"");

			Debug.Write("{");
			for (int i = 0; i < menuItems.Length; i++)
			{
				if (i > 0)
					Debug.Write(", ");

				Debug.Write($"\"{menuItems[i]}\"");
			}
			Debug.WriteLine("}");//*/
			#endregion

			this.parent.Var_2fa2_DialogMousePressed = false;
			this.parent.Var_2f9c_MenuBoxHelpRequested = false;

			// Determine maximum line width and height
			int lineHeight = this.parent.Graphics.F0_VGA_11ae_GetTextHeight(this.parent.Var_aa_Screen0_Rectangle.FontID);

			if (lineHeight == 9)
			{
				lineHeight--;
			}

			if (this.parent.Var_3936 != -1)
			{
				lineHeight = 8;

				// the leaders' letters are 9 or 10 pixels high: in the original the tails of one line reach into the next. Not
				// so with the replacement pictures and texts, whose lines are as far apart as the letters need, if they fit
				if (this.parent.MapManagement.Renderer != null)
				{
					int letterHeight = this.parent.Graphics.F0_VGA_11ae_GetTextHeight(this.parent.Var_aa_Screen0_Rectangle.FontID);
					int lines = Math.Max(menuItems.Length, 1);
					lineHeight = Math.Clamp((this.parent.ScreenSize.Height - y - 7) / lines, lineHeight, Math.Max(letterHeight, lineHeight));
				}
			}

			List<int> optionIndexes = new();
			List<char> optionChars = new();
			int selectedOptionIndex = 0;
			int maxContentWidth = this.parent.ScreenSize.Width - (windowFrame ? 8 : 0) - x - ((windowFrame && this.parent.Var_2f9e_MessageBoxStyle != MenuBoxReportTypeEnum.None) ? 44 : 0);
			int maxContentHeight = this.parent.ScreenSize.Height - (windowFrame ? 8 : 0) - y;
			int maxLineWidth = 0;
			int maxLineCount = (maxContentHeight - (helpOption && windowFrame ? 8 : 0)) / lineHeight;

			// limit the number of available lines to window height
			if (menuItems.Length > maxLineCount)
			{
				TestProbe.LayoutProblem($"lines cut off (more than {maxLineCount} fit below y {y}): '{menuItems[maxLineCount].Trim()}'");

				Array.Resize(ref menuItems, maxLineCount);
			}

			// Detect default checked char, it can be a simple space or a bullet, but not checkmark '^'
			char defaultCheckedChar = '\x0';

			for (int i = 0; i < menuItems.Length; i++)
			{
				string menuItem = menuItems[i];

				if (defaultCheckedChar == '\x0' && (menuItem.StartsWith(' ') || menuItem.StartsWith('_')))
				{
					defaultCheckedChar = menuItem[0];
					break;
				}
			}

			for (int i = 0; i < menuItems.Length; i++)
			{
				string menuItem = menuItems[i];
				int itemWidth = this.parent.Graphics.GetDrawStringSize(this.parent.Var_aa_Screen0_Rectangle.FontID, menuItem).Width;

				if (optionIndexes.Count > 0 && !menuItem.StartsWith(defaultCheckedChar) && menuItem.StartsWith(' '))
				{
					menuItem = defaultCheckedChar + menuItem;

					// treat this as exception for now
					throw new Exception($"The menu items are not properly formed, the offending menu text: '{menuString}'");
				}

				if (itemWidth > maxContentWidth)
				{
					TestProbe.LayoutProblem($"text cut off (wider than the {maxContentWidth} pixels from x {x} to the screen edge): '{menuItem.Trim()}'");
				}

				// Trim the item to the available content size
				while (itemWidth > maxContentWidth)
				{
					menuItem = menuItem.Substring(0, menuItem.Length - 1);
					itemWidth = this.parent.Graphics.GetDrawStringSize(this.parent.Var_aa_Screen0_Rectangle.FontID, menuItem + "...").Width;

					if (itemWidth <= maxContentWidth)
					{
						menuItem += "...";
						menuItems[i] = menuItem;
					}
				}

				if (itemWidth > maxLineWidth)
				{
					maxLineWidth = itemWidth;
				}

				// detect options and select check marks if necessary
				if (menuItem.StartsWith(defaultCheckedChar))
				{
					optionIndexes.Add(i);

					// test if this option is checked
					if ((this.parent.Var_d7f2_MenuBoxCheckedOptions & (0x1 << optionIndexes.Count - 1)) != 0)
					{
						// Current default is to pass space as first character and then amend it to a check mark (if selected)
						menuItems[i] = '^' + menuItem.Substring(1);
					}

					// These are the shortcut characters which can be selected with the keyboard
					// !!! To do: What if the shortcut characters have a duplicate?
					if (menuItem.Length > 1)
					{
						optionChars.Add(char.ToLower(menuItem[1]));
					}
					else
					{
						optionChars.Add('\0');
					}
				}
			}

			bool reportStyle = windowFrame && this.parent.Var_2f9e_MessageBoxStyle != MenuBoxReportTypeEnum.None;

			// as the original: the text 5 pixels in from x and y, with or without a frame (a box with an advisor's picture
			// keeps its own layout)
			// (a report's title is 47 pixels in and 4 down, its other lines a pixel lower, its picture 2 in and 2 down, as in
			// the original)
			int contentLeft = reportStyle ? x + 47 : x + 5;
			int contentTop = reportStyle ? y + 5 : y + 5;
			int titleRaise = reportStyle ? 1 : 0;
			int contentWidth = maxLineWidth;
			int contentHeight = Math.Max((menuItems.Length * lineHeight) + (helpOption && windowFrame ? 8 : 0), ((windowFrame && this.parent.Var_2f9e_MessageBoxStyle != MenuBoxReportTypeEnum.None) ? 60 : 0));

			// (a report's text starts 47 pixels in, after its picture: like any box, it ends 3 pixels after the text, as the
			// original's)
			int windowWidth = contentWidth + (windowFrame ? 8 : 0) + ((windowFrame && this.parent.Var_2f9e_MessageBoxStyle != MenuBoxReportTypeEnum.None) ? 42 : 0);
			// the original's frame is 6 pixels taller than the lines it holds
			// (a report's is 1 pixel taller than its picture, as the original's)
			int windowHeight = contentHeight + (windowFrame ? (reportStyle ? 1 : 6) : 0);

			// (with more choices than fit beside the picture, the line that offers help must still be inside the frame)
			if (reportStyle && helpOption)
			{
				windowHeight = Math.Max(windowHeight, (menuItems.Length * lineHeight) + 14);
			}

			// a box that does not fit to the right of x, as with the name of a long city in it, moves to the left
			if (windowFrame && x + windowWidth >= this.parent.ScreenSize.Width - 2)
			{
				int shift = x - Math.Max(0, Math.Min(x, this.parent.ScreenSize.Width - 4 - windowWidth));
				x -= shift;
				contentLeft -= shift;
			}

			// a box that reaches one edge of the screen, with space left on the other side, looks off center
			if (x >= 16 && x + windowWidth >= this.parent.ScreenSize.Width - 2)
			{
				TestProbe.LayoutProblem($"box touches the right edge of the screen but starts at x {x}: '{menuItems[0].Trim()}'");
			}

			// Adjust default selected option (if selected)
			if (this.parent.Var_2f9a_MenuBoxDefaultOptionIndex != -1)
			{
				selectedOptionIndex = Math.Min(optionIndexes.Count - 1, this.parent.Var_2f9a_MenuBoxDefaultOptionIndex);
			}

			// Determine colors
			int textColor;
			int backgroundColor = 7;
			int highlightColor = 22;
			int selectedColor = 11;
			bool isPaperPanel = false;

			if (y == 139)
			{
				highlightColor = 8;
			}

			if (!windowFrame && y != 139)
			{
				// in this case we want for a background color to be as color on the screen
				backgroundColor = this.parent.Graphics.F0_VGA_038c_GetPixel(0, x, y);
				highlightColor = -1;

				if (backgroundColor == PaperColor)
				{
					isPaperPanel = true;
					selectedColor = SelectedPaperColor;
				}
			}

			if (!windowFrame && (optionIndexes.Count > 0 || y == 139) &&
				!IsPlainBackground(contentLeft - 2, contentTop - 1, maxLineWidth + 5, contentHeight, backgroundColor, highlightColor))
			{
				int panelColor = this.parent.Graphics.F0_VGA_038c_GetPixel(0, contentLeft - 1, contentTop - 1);

				// a replacement picture with a plain panel of its own along the bottom, as the original's: dark text on it
				isPaperPanel = y == 139 && panelColor == PaperColor && IsPlainBackground(contentLeft - 2, contentTop - 1, maxLineWidth + 5, contentHeight, panelColor, panelColor);

				if (isPaperPanel)
				{
					backgroundColor = panelColor;
					highlightColor = -1;
					selectedColor = SelectedPaperColor;
				}
			}

			if (!isPaperPanel && !windowFrame && (optionIndexes.Count > 0 || y == 139) &&
				!IsPlainBackground(contentLeft - 2, contentTop - 1, maxLineWidth + 5, contentHeight, backgroundColor, highlightColor))
			{
				// The text is drawn straight on the picture, and the selected choice is shown by recoloring the picture's plain
				// greys behind it. A painted picture has none: the text gets a panel of its own, as other menus have
				backgroundColor = 7;
				highlightColor = 22;

				this.parent.DrawTools.FillRectangleWithDoubleShadow(contentLeft - 5, contentTop - 4, maxLineWidth + 11, contentHeight + 6, 7);
			}

			// the bar of the selected choice, which on a picture's paper panel leaves the same space on both sides
			int barLeft = contentLeft - 2;
			int barWidth = maxLineWidth + 5;

			if (isPaperPanel && y == 139)
			{
				barWidth = Math.Max(barWidth, 320 - (2 * barLeft));
			}

			textColor = isPaperPanel ? 1 : ((backgroundColor == 15) ? 3 : 15);

			if (windowFrame)
			{
				this.parent.DrawTools.FillRectangleWithDoubleShadow(x, y, windowWidth, windowHeight, 7);

				if (this.parent.Var_2f9e_MessageBoxStyle != MenuBoxReportTypeEnum.None)
				{
					// This is dialog image being drawn

					if (this.parent.Var_2f9e_MessageBoxStyle == MenuBoxReportTypeEnum.DefenseMinisterReport ||
						this.parent.Var_2f9e_MessageBoxStyle == MenuBoxReportTypeEnum.DomesticAdvisorReport ||
						this.parent.Var_2f9e_MessageBoxStyle == MenuBoxReportTypeEnum.ForeignMinisterReport ||
						this.parent.Var_2f9e_MessageBoxStyle == MenuBoxReportTypeEnum.ScienceAdvisorReport)
					{
						this.parent.DrawTools.DrawAdvisor((int)this.parent.Var_2f9e_MessageBoxStyle - 3, contentLeft - 45, contentTop - 3, -1, -1);
					}
					else
					{
						// Instruction address 0x2d05:0x06c8, size: 5
						this.parent.Graphics.F0_VGA_0c3e_DrawBitmapToScreen(this.parent.Var_aa_Screen0_Rectangle, 
							contentLeft - 45, contentTop - 2, this.parent.Array_df62[(int)this.parent.Var_2f9e_MessageBoxStyle]);
					}
				}
			}

			if (windowFrame && helpOption)
			{
				int fontID = this.parent.Var_aa_Screen0_Rectangle.FontID;
				this.parent.Var_aa_Screen0_Rectangle.FontID = 2;

				string helpText = "(HELP AVAILABLE)";
				GSize helpSize = this.parent.Graphics.GetDrawStringSize(this.parent.Var_aa_Screen0_Rectangle.FontID, helpText);

				// Instruction address 0x2d05:0x0787, size: 5
				this.parent.DrawTools.DrawStringToScreen0(helpText, contentLeft + contentWidth - helpSize.Width,
					Math.Min(contentTop + contentHeight, y + windowHeight - 1) - helpSize.Height, 10);

				this.parent.Var_aa_Screen0_Rectangle.FontID = fontID;
			}

			this.parent.Var_aa_Screen0_Rectangle.FrontColor = (byte)textColor;

			int optionIndex = -1;

			for (int i = 0; i < menuItems.Length; i++)
			{
				string menuItem = menuItems[i];

				if (optionIndexes.Count > 0)
				{
					if (optionIndex == -1 && i == optionIndexes[0])
					{
						optionIndex = 0;
					}
					else if (optionIndex != -1)
					{
						if (optionIndex < optionIndexes.Count)
						{
							optionIndex++;
						}
						else
						{
							throw new Exception("Run out of options. This should never happen.");
						}
					}
				}

				if (optionIndex == -1)
				{
					if (lineHeight > 9 && !isPaperPanel)
					{
						// Instruction address 0x2d05:0x08c6, size: 5
						this.parent.DrawTools.DrawStringWithShadowToScreen0(menuItem, contentLeft, contentTop + (i * lineHeight) - ((i == 0) ? titleRaise : 0), (byte)textColor);
					}
					else
					{
						// Instruction address 0x2d05:0x08c6, size: 5
						this.parent.DrawTools.DrawStringToScreen0(menuItem, contentLeft, contentTop + (i * lineHeight) - ((i == 0) ? titleRaise : 0), (byte)textColor);
					}
				}
				else
				{
					if ((this.parent.Var_b276_MenuBoxDisabledOptions & (0x1 << optionIndex)) != 0)
					{
						// Instruction address 0x2d05:0x0834, size: 5
						// a disabled option is drawn in colour 3 (dark cyan), as the original's 0x2d05:0x0829 has it
						this.parent.DrawTools.DrawStringToScreen0(menuItem, contentLeft, contentTop + (i * lineHeight) - ((i == 0) ? titleRaise : 0), 3);
					}
					else
					{
						// Instruction address 0x2d05:0x0834, size: 5
						this.parent.DrawTools.DrawStringToScreen0(menuItem, contentLeft, contentTop + (i * lineHeight) - ((i == 0) ? titleRaise : 0), 0);
					}
				}
			}

			if (reportStyle && menuItems.Length > 0)
			{
				// as the original: a report's title is underlined in cyan, from its first pixel to two past its last
				int titleWidth = this.parent.Graphics.GetDrawStringSize(this.parent.Var_aa_Screen0_Rectangle.FontID, menuItems[0]).Width;

				this.parent.Graphics.F0_VGA_0599_DrawLine(this.parent.Var_aa_Screen0_Rectangle,
					contentLeft, contentTop - titleRaise + 7, contentLeft + titleWidth, contentTop - titleRaise + 7, 11);
			}

			if (emptyKeyboardAndMouse)
			{
				// Instruction address 0x2d05:0x003e, size: 5
				this.parent.CommonTools.ClearKeyboardAndMouseEvents();
			}

			if (this.parent.Var_db38 == 0)
			{
				MouseEvent mouseEvent = this.parent.GetMouseEvent();

				int oldMouseX = mouseEvent.Position.X;
				int oldMouseY = mouseEvent.Position.Y;
				int oldSelectedOptionIndex = -1;
				bool mouseActive = false;
				bool exitLoop = false;

				while (true)
				{
					if (this.parent.Var_3936 != -1)
					{
						this.parent.LeaderInteraction.F6_0000_1b33();
					}

					//this.parent.Var_db3a_MouseButton = 0;

					mouseEvent = this.parent.GetMouseEvent();

					if (mouseEvent.Position.X >= contentLeft && mouseEvent.Position.X <= contentLeft + contentWidth &&
						mouseEvent.Position.Y >= contentTop && mouseEvent.Position.Y <= contentTop + contentHeight)
					{
						if (mouseEvent.Position.X != oldMouseX && mouseEvent.Position.Y != oldMouseY)
						{
							int selectedLine = ((mouseEvent.Position.Y - contentTop) / lineHeight);

							for (int i = 0; i < optionIndexes.Count; i++)
							{
								if (selectedLine == optionIndexes[i])
								{
									selectedOptionIndex = i;
									mouseActive = true;
									break;
								}
							}

							oldMouseX = mouseEvent.Position.X;
							oldMouseY = mouseEvent.Position.Y;
						}
					}
					else if (mouseActive && mouseEvent.Buttons != MouseButtonsEnum.None)
					{
						selectedOptionIndex = -1;
						exitLoop = true;
					}

					if (!mouseActive && mouseEvent.Buttons == MouseButtonsEnum.None)
					{
						mouseActive = true;
					}
					else if (mouseActive)
					{
						if (mouseEvent.Buttons == MouseButtonsEnum.Left)
						{
							this.parent.Var_2fa2_DialogMousePressed = true;

							if (selectedOptionIndex == oldSelectedOptionIndex)
							{
								exitLoop = true;
							}
						}
						else if (mouseEvent.Buttons == MouseButtonsEnum.Right)
						{
							if (helpOption && selectedOptionIndex == oldSelectedOptionIndex)
							{
								this.parent.Var_2f9c_MenuBoxHelpRequested = true;
								exitLoop = true;
							}
						}
					}

					// Instruction address 0x2d05:0x01db, size: 5
					if (this.parent.kbhit() != 0)
					{
						// Instruction address 0x2d05:0x01e5, size: 3
						int pressedKey = this.parent.CommonTools.GetNavigationKey();

						switch (pressedKey)
						{
							case 0xd:
							case 0x20:
								if ((this.parent.Var_b276_MenuBoxDisabledOptions & (0x1 << selectedOptionIndex)) == 0)
								{
									exitLoop = true;
								}
								break;

							case 0x1b:
								selectedOptionIndex = -1;
								exitLoop = true;
								break;

							case 0x2300:
								this.parent.Var_2f9c_MenuBoxHelpRequested = true;
								exitLoop = true;
								break;

							case 0x2f00:
								this.parent.GameData.GameSettingFlags.Sound ^= true;

								if (!this.parent.GameData.GameSettingFlags.Sound)
								{
									// Instruction address 0x2d05:0x03ad, size: 5
									this.parent.CommonTools.PlayTune(1, 0);
								}
								break;

							case 0x4800:
								if (selectedOptionIndex == -1 && optionIndexes.Count > 0)
								{
									selectedOptionIndex = 0;
								}
								else if (selectedOptionIndex > 0)
								{
									selectedOptionIndex--;
								}
								break;

							case 0x5000:
								if (selectedOptionIndex == -1 && optionIndexes.Count > 0)
								{
									selectedOptionIndex = 0;
								}
								else if (selectedOptionIndex < optionIndexes.Count - 1)
								{
									selectedOptionIndex++;
								}
								break;

							default:
								char ch = char.ToLower((char)pressedKey);

								for (int i = 0; i < optionChars.Count; i++)
								{
									int index = (selectedOptionIndex + 1 + i) % optionIndexes.Count;

									if (optionChars[index] != '\0' && optionChars[index] == ch)
									{
										selectedOptionIndex = index;
										break;
									}
								}
								break;
						}
					}

					if (selectedOptionIndex < 0 || selectedOptionIndex >= optionIndexes.Count)
					{
						selectedOptionIndex = -1;
					}

					if (selectedOptionIndex != oldSelectedOptionIndex)
					{
						// a disabled option is written in a colour of the selection bar, which would wipe it out: it is written
						// again after each change, dark grey on the bar
						void WriteDisabledOption(int option, byte color)
						{
							if ((this.parent.Var_b276_MenuBoxDisabledOptions & (0x1 << option)) != 0)
							{
								int line = optionIndexes[option];
								this.parent.DrawTools.DrawStringToScreen0(menuItems[line], contentLeft, contentTop + (line * lineHeight) - ((line == 0) ? titleRaise : 0), color);
							}
						}

						if (oldSelectedOptionIndex != -1)
						{
							int oldLineIndex = optionIndexes[oldSelectedOptionIndex];

							// Instruction address 0x2d05:0x027c, size: 5
							this.parent.Graphics.F0_VGA_009a_ReplaceColor(this.parent.Var_aa_Screen0_Rectangle,
								barLeft, contentTop + (oldLineIndex * lineHeight) - 1, barWidth, lineHeight, (byte)selectedColor, (byte)backgroundColor);

							if (highlightColor != -1)
							{
								// Instruction address 0x2d05:0x02b2, size: 5
								this.parent.Graphics.F0_VGA_009a_ReplaceColor(this.parent.Var_aa_Screen0_Rectangle,
									barLeft, contentTop + (oldLineIndex * lineHeight) - 1, barWidth, lineHeight, 3, (byte)highlightColor);
							}

							WriteDisabledOption(oldSelectedOptionIndex, 3);
						}

						if (selectedOptionIndex != -1)
						{
							int lineIndex = optionIndexes[selectedOptionIndex];

							if (TestProbe.CheckLayout &&
								!IsPlainBackground(barLeft, contentTop + (lineIndex * lineHeight) - 1, barWidth, lineHeight, backgroundColor, highlightColor))
							{
								TestProbe.LayoutProblem($"the selected choice does not stand out from the others: '{menuItems[lineIndex].Trim()}'");
							}

							// Instruction address 0x2d05:0x02ee, size: 5
							this.parent.Graphics.F0_VGA_009a_ReplaceColor(this.parent.Var_aa_Screen0_Rectangle,
								barLeft, contentTop + (lineIndex * lineHeight) - 1, barWidth, lineHeight, (byte)backgroundColor, (byte)selectedColor);

							if (highlightColor != -1)
							{
								// Instruction address 0x2d05:0x0324, size: 5
								this.parent.Graphics.F0_VGA_009a_ReplaceColor(this.parent.Var_aa_Screen0_Rectangle,
									barLeft, contentTop + (lineIndex * lineHeight) - 1, barWidth, lineHeight, (byte)highlightColor, 3);
							}

							WriteDisabledOption(selectedOptionIndex, 8);
						}

						oldSelectedOptionIndex = selectedOptionIndex;
					}

					if (exitLoop)
					{
						if (selectedOptionIndex != -1)
						{
							if (!this.parent.GlobalPreferences.Debug.FastMode)
								this.parent.CommonTools.WaitTimer(20);
						}
						else
						{
							this.parent.Var_2f9c_MenuBoxHelpRequested = false;
						}

						break;
					}
				}

				this.parent.Var_2f9e_MessageBoxStyle = MenuBoxReportTypeEnum.None;
				this.parent.Var_2f9a_MenuBoxDefaultOptionIndex = -1;
				this.parent.Var_b276_MenuBoxDisabledOptions = 0;
				this.parent.Var_d7f2_MenuBoxCheckedOptions = 0;

				return selectedOptionIndex;
			}

			this.parent.Var_db38 = 0;

			return -1;
		}

		/// <summary>
		/// Shows the inline menu with options to choose from
		/// </summary>
		/// <param name="stringPtr"></param>
		/// <param name="x"></param>
		/// <param name="y"></param>
		/// <returns></returns>
		public int ShowInlineDialog(string menuText, int x, int y)
		{
			if (this.parent.BotsOnly)
				return this.parent.Seat?.Dialog(menuText) ?? 0;

			//this.oCPU.Log.EnterBlock($"F6_0000_251d(0x{stringPtr:x4}, {x}, {y})");

			// function body
			// Instruction address 0x0000:0x2546, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_aa_Screen0_Rectangle, 0, 128, 320, 72, this.parent.Var_19d4_Screen1_Rectangle, 0, 128);

			// Instruction address 0x0000:0x2567, size: 5
			int selectedChoice = F0_2d05_0031_ShowMenuBox(menuText, x, y, false, false, true);

			// Instruction address 0x0000:0x2595, size: 5
			this.parent.Graphics.F0_VGA_07d8_DrawImage(this.parent.Var_19d4_Screen1_Rectangle, 0, 128, 320, 72, this.parent.Var_aa_Screen0_Rectangle, 0, 128);

			return selectedChoice;
		}

		/// <summary>
		/// A question with choices over the lower part of the screen, as under a leader: there is room for five of them. When there are
		/// more, as the rivals in a game of 14 civilizations, they are shown four at a time, with a line that leads to the next ones
		/// </summary>
		/// <returns>The number of the choice, or -1</returns>
		public int ShowInlineChoice(string question, IReadOnlyList<string> choices, int x, int y)
		{
			const int Room = 5;
			const int PageSize = Room - 1;

			if (this.parent.BotsOnly || choices.Count <= Room)
				return ShowInlineDialog($"{question}\n {string.Join("\n ", choices)}\n", x, y);

			int first = 0;

			while (true)
			{
				int count = Math.Min(PageSize, choices.Count - first);
				int answer = ShowInlineDialog($"{question}\n {string.Join("\n ", choices.Skip(first).Take(count))}\n More...\n", x, y);

				if (answer != count)
					return (answer == -1) ? -1 : first + answer;

				first = (first + count < choices.Count) ? first + count : 0;
			}
		}

		/// <summary>
		/// The colors of the text panels in the replacement pictures (under a leader, for example): paper, and the ochre of the selected choice
		/// </summary>
		private const int PaperColor = PlayerPalette.Paper;
		private const int SelectedPaperColor = 230;

		/// <summary>
		/// Is at least half of this part of the screen in one of the two colors that a selected choice recolors? If not, the
		/// selection could not be seen there.
		/// </summary>
		private bool IsPlainBackground(int x, int y, int width, int height, int color, int secondColor)
		{
			int count = 0;
			int total = 0;

			for (int i = Math.Max(y, 0); i < Math.Min(y + height, this.parent.ScreenSize.Height); i++)
			{
				for (int j = Math.Max(x, 0); j < Math.Min(x + width, this.parent.ScreenSize.Width); j++)
				{
					int pixel = this.parent.Graphics.F0_VGA_038c_GetPixel(0, j, i);

					if (pixel == color || pixel == secondColor)
						count++;

					total++;
				}
			}

			return count * 2 >= total;
		}
	}
}
