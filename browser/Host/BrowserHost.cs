using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.JavaScript;
using OpenCiv1.Graphics;
using OpenCiv1.UI;

namespace OpenCiv1.Browser
{
	/// <summary>
	/// Runs the game in a web page, in place of the desktop MainWindow: the game runs on its own thread
	/// as on the desktop, and this loop (on the page's .NET thread) shows its screen on the page's canvas,
	/// passes keys and mouse events from the page to the game, and shows the game's dialogs.
	/// All calls go from .NET to the page (main.js), never the other way, so no thread waits on the page.
	/// </summary>
	public static partial class BrowserHost
	{
		[JSImport("present", "main.js")]
		private static partial void Present(int address, int width, int height, int mapAddress, int mapWidth, int originX, int originY, int focusX, int focusY);

		[JSImport("nextFrame", "main.js")]
		private static partial Task NextFrame();

		[JSImport("storeFile", "main.js")]
		private static partial void StoreFile(string path, [JSMarshalAs<JSType.MemoryView>] Span<byte> data);

		[JSImport("pollInput", "main.js")]
		private static partial string PollInput();

		[JSImport("setStatus", "main.js")]
		private static partial void SetStatus(string text);

		[JSImport("titleShown", "main.js")]
		private static partial void TitleShown(bool shown);

		[JSImport("showPrompt", "main.js")]
		internal static partial string? Prompt(string text, string defaultValue);

		[JSImport("showConfirm", "main.js")]
		internal static partial bool Confirm(string text);

		[JSImport("showAlert", "main.js")]
		internal static partial void Alert(string text);

		[JSImport("publishState", "main.js")]
		private static partial void PublishState(string json);

		[JSImport("screenWanted", "main.js")]
		private static partial bool ScreenWanted();

		[JSImport("publishScreen", "main.js")]
		private static partial void PublishScreen(string base64);

		[JSImport("takeCommand", "main.js")]
		private static partial string TakeCommand();

		[JSImport("publishAnswer", "main.js")]
		private static partial void PublishAnswer(string answer);

		// with ?test in the page address: the game's state is published to the page for the browser test suite
		private static readonly bool testMode = Environment.GetEnvironmentVariable("OPENCIV1_TEST") == "1";
		private static long framesShown = 0;

		private static readonly ConcurrentQueue<Action> pageRequests = new();
		private static OpenCiv1Game? game;
		private static Exception? gameException;
		private static readonly Dictionary<string, (long Length, DateTime Time)> storedFiles = new();
		private static long lastFileCheck = 0;
		private static MouseEvent lastMouseEvent = new MouseEvent(new GPoint(0, 0), MouseButtonsEnum.None);

		public static async Task Main(string[] args)
		{
			Console.WriteLine($"OpenCiv1: data '{OpenCiv1Game.ResourcePath}', user folder '{OpenCiv1Game.MainPath}', custom art in '{string.Join("', '", CustomAssets.Folders)}'");

			// a page has no separate windows: text is typed in a box on the game screen, as in the original game
			TextBoxDialogues.UseGameTextBox = true;

			game = new OpenCiv1Game(null!);

			Thread gameThread = new Thread(GameThread)
			{
				Name = "OpenCiv1 game thread",
				IsBackground = true
			};
			// files the page restored from the browser's storage count as stored
			CheckForChangedFiles(false);
			gameThread.Start();

			int width = CustomAssets.HiResEnabled ? OpenCiv1Game.ScreenWidth * GBitmap.HiResScale : OpenCiv1Game.ScreenWidth;
			int height = CustomAssets.HiResEnabled ? 200 * GBitmap.HiResScale : 200;
			uint[] frame = new uint[width * height];
			GCHandle frameHandle = GCHandle.Alloc(frame, GCHandleType.Pinned);
			IntPtr frameAddress = frameHandle.AddrOfPinnedObject();
			// which of the screen's 320 (352) x 200 pixels are the painted map: the page tilts those only
			byte[] mapMask = new byte[OpenCiv1Game.ScreenWidth * 200];
			GCHandle mapHandle = GCHandle.Alloc(mapMask, GCHandleType.Pinned);
			IntPtr mapAddress = mapHandle.AddrOfPinnedObject();
			bool first = true;
			long frames = 0, renderTime = 0, presentTime = 0;
			int framesSinceRedraw = 0;
			// the page's button for the original game's files is there until a game is chosen
			bool titleShown = true;

			while (gameThread.IsAlive)
			{
				ReadInput(PollInput());

				if (titleShown != (game.Var_6b32_SelectedGameType == -1))
				{
					titleShown = !titleShown;
					TitleShown(titleShown);
				}

				// by the clock, not by frames: a slow page shows only a few a second, and a saved game must not wait for them
				if (Environment.TickCount64 - lastFileCheck >= 1000)
				{
					lastFileCheck = Environment.TickCount64;
					CheckForChangedFiles(true);
				}

				while (pageRequests.TryDequeue(out Action? request))
				{
					request();
				}

				if (game.Graphics.Screens.ContainsKey(0))
				{
					GBitmap screen = game.Graphics.Screens.GetValueByKey(0);

					// redraw when the game has changed its screen, and every half second in any case
					bool changed = screen.Modified || first;

					if (changed || ++framesSinceRedraw >= 30)
					{
						long start = System.Diagnostics.Stopwatch.GetTimestamp();
						GPoint view = new GPoint(0, 0);
						bool complete;

						lock (OpenCiv1Game.GraphicsLock)
						{
							// a new view of the map is shown when all of it is drawn
							complete = !game.IsDrawingMap;

							if (complete)
							{
								// cleared before copying: drawing that happens during the copy marks the screen again
								screen.Modified = false;
								view = new GPoint(game.Var_d4cc_MapViewX, game.Var_d75e_MapViewY);
								Render(screen, frame, width);

								if (screen.PresentOffset == 0 && screen.Width * screen.Height == mapMask.Length)
									screen.CopyMapMask(mapMask);
								else
									Array.Clear(mapMask);
							}
						}

						if (!complete)
						{
							await NextFrame();
							continue;
						}

						framesSinceRedraw = 0;

						long rendered = System.Diagnostics.Stopwatch.GetTimestamp();
						// the map square at the view's top left, and the active unit's (-1, -1 without one): the zoomed map follows them
						GPoint focus = game.MapFocus;
						Present((int)frameAddress, width, height, (int)mapAddress, OpenCiv1Game.ScreenWidth,
							view.X, view.Y, focus.X, focus.Y);
						framesShown += changed ? 1 : 0;
						first = false;
						frames++;
						renderTime += rendered - start;
						presentTime += System.Diagnostics.Stopwatch.GetTimestamp() - rendered;

						if (frames % 20 == 0)
						{
							Console.WriteLine($"OpenCiv1 frames: {frames}, average render {renderTime * 1000.0 / System.Diagnostics.Stopwatch.Frequency / 20:F0} ms, " +
								$"present {presentTime * 1000.0 / System.Diagnostics.Stopwatch.Frequency / 20:F0} ms");
							renderTime = presentTime = 0;
						}
					}
				}

				if (testMode)
				{
					// a test command that changes the game (as the desktop test runner's), answered at once
					string command = TakeCommand();

					if (command.Length > 0)
					{
						string[] parts = command.Split(' ', 2);
						string answer;

						try
						{
							answer = TestProbe.RunGameCommand(game!, parts[0], (parts.Length > 1) ? parts[1] : "") ?? $"unknown command '{parts[0]}'";
						}
						catch (Exception e)
						{
							answer = $"error: {e.Message}";
						}

						PublishAnswer(answer);
					}
				}

				if (testMode)
				{
					// every frame: the suite decides on the state what to press next
					PublishState(DescribeState(gameThread.IsAlive));

					// the suite compares the game's own screen with the desktop build's
					if (ScreenWanted())
					{
						byte[]? rgb = TestProbe.ScreenRgb(game!);
						PublishScreen(rgb == null ? "" : Convert.ToBase64String(rgb));
					}
				}

				// the page answers at its next screen refresh (no .NET timers: they can fail with WebAssembly threads)
				await NextFrame();
			}

			frameHandle.Free();
			mapHandle.Free();

			if (testMode)
			{
				PublishState(DescribeState(false));
			}
			TitleShown(true);     // (also after an error with files the game can not use: they can be removed there)
			SetStatus(gameException == null ? "The game has ended. Reload the page to play again." :
				$"The game stopped with an error: {gameException.Message}");
		}

		private static string DescribeState(bool running) => TestProbe.DescribeState(game!, running, framesShown, gameException);

		/// <summary>
		/// Saved games and settings live in memory only, so about once a second the files the game has written
		/// (in its user folder and data folder) are compared with the last check, and new or changed ones are
		/// handed to the page, which keeps them in the browser's storage and restores them at the next visit.
		/// A file caught while being written is simply stored again, complete, at the next check.
		/// </summary>
		private static void CheckForChangedFiles(bool store)
		{
			foreach (string folder in new[] { OpenCiv1Game.MainPath, OpenCiv1Game.ResourcePath })
			{
				if (!Directory.Exists(folder))
					continue;

				foreach (string file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
				{
					if (file.Contains($"{Path.DirectorySeparatorChar}{CustomAssets.FolderName}{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
						continue;

					FileInfo info = new FileInfo(file);
					(long, DateTime) state = (info.Length, info.LastWriteTimeUtc);

					if (storedFiles.TryGetValue(file, out (long, DateTime) known) && known == state)
						continue;

					storedFiles[file] = state;

					if (store)
					{
						try
						{
							StoreFile(file, File.ReadAllBytes(file));
						}
						catch (IOException e)
						{
							Console.WriteLine($"Can not store '{file}': {e.Message}");
						}
					}
				}
			}
		}

		/// <summary>Runs an action on the page's thread and waits for it: used by the dialogs, from the game thread.</summary>
		internal static T RunOnPage<T>(Func<T> action)
		{
			T result = default!;
			using ManualResetEventSlim done = new ManualResetEventSlim(false);

			pageRequests.Enqueue(() =>
			{
				try
				{
					result = action();
				}
				finally
				{
					done.Set();
				}
			});

			done.Wait();

			return result;
		}

		private static void GameThread()
		{
			try
			{
				game!.Start();
			}
			catch (ApplicationExitException)
			{
			}
			catch (Exception ex)
			{
				gameException = ex;
				Console.WriteLine($"Game error: {ex}");
			}
		}

		/// <summary>The screen as 0xAARRGGBB values (little endian: B, G, R, A bytes); the page swaps them for the canvas.</summary>
		private static void Render(GBitmap screen, uint[] frame, int width)
		{
			if (width > screen.Width)
			{
				screen.RenderHiRes(frame, width, 0, 0, true);
				return;
			}

			// a wide screen without the map: its first 320 columns, between black bars
			int offset = screen.PresentOffset;
			int shown = (offset > 0) ? 320 : screen.Width;

			for (int y = 0; y < screen.Height; y++)
			{
				for (int x = 0; x < screen.Width; x++)
				{
					uint colour = 0xff000000;

					if (x >= offset && x < offset + shown)
					{
						Avalonia.Media.Color color = screen.Palette[screen.Pixels[(y * screen.Width) + x - offset]];
						colour |= ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
					}

					frame[(y * screen.Width) + x] = colour;
				}
			}
		}

		/// <summary>
		/// Input from the page, one event per line: "k CODE" (a key, already in the game's key codes),
		/// "m X Y BUTTONS" (mouse, in the screen's coordinates as shown: 320 or, for the wide map view, 352 x 200).
		/// </summary>
		private static void ReadInput(string input)
		{
			if (string.IsNullOrEmpty(input) || game == null)
				return;

			foreach (string line in input.Split('\n', StringSplitOptions.RemoveEmptyEntries))
			{
				string[] parts = line.Split(' ');

				if (parts[0] == "k" && parts.Length > 1 && int.TryParse(parts[1], out int key))
				{
					lock (OpenCiv1Game.KeyboardAndMouseLock)
					{
						game.Keys.Enqueue(key);
					}
				}
				else if (parts[0] == "m" && parts.Length > 3 &&
					int.TryParse(parts[1], out int x) && int.TryParse(parts[2], out int y) && int.TryParse(parts[3], out int buttons))
				{
					// past the bar when a wide screen centres a screen without the map
					int offset = game.Graphics.Screens.ContainsKey(0) ? game.Graphics.Screens.GetValueByKey(0).PresentOffset : 0;
					x = Math.Clamp(x - offset, 0, (offset > 0) ? 319 : OpenCiv1Game.ScreenWidth - 1);

					AddMouseEvent(new GPoint(x, y), (MouseButtonsEnum)buttons);
				}
			}
		}

		/// <summary>The same queueing as the desktop window: moves without buttons replace each other, button changes are kept.</summary>
		private static void AddMouseEvent(GPoint position, MouseButtonsEnum buttons)
		{
			if (lastMouseEvent.Position == position && lastMouseEvent.Buttons == buttons)
				return;

			lastMouseEvent = new MouseEvent(position, buttons);

			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				List<MouseEvent> events = game!.MouseEvents;

				if (buttons == MouseButtonsEnum.None)
				{
					if (events.Count > 0 && events[^1].Buttons == MouseButtonsEnum.None)
					{
						events.RemoveAt(events.Count - 1);
					}

					events.Add(new MouseEvent(position, buttons));
				}
				else if (events.Count == 0 || events[^1].Buttons != buttons)
				{
					events.Add(new MouseEvent(position, buttons));
				}
			}
		}
	}
}
