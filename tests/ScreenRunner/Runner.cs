using System.Diagnostics;
using System.IO.Compression;
using OpenCiv1.Graphics;
using OpenCiv1.UI;

namespace OpenCiv1
{
	/// <summary>
	/// Plays the game from a script without a window (see README.md for the script commands).
	/// After each key or click it waits until the game has taken the input and the screen is still;
	/// it fails when the game throws, or does not take an input within the time limit (a freeze).
	/// </summary>
	public static class Runner
	{
		private static readonly Queue<string> answers = new();
		private static readonly object logLock = new();
		private static StreamWriter? logFile;
		private static OpenCiv1Game? game;
		private static Exception? gameException;
		private static bool gameEnded;
		private static string outputFolder = ".";
		private static double timeLimit = 20;

		public static int Main(string[] args)
		{
			if (args.Length < 2)
			{
				Console.WriteLine("ScreenRunner SCRIPT OUTPUT_FOLDER [--data DIR] [--art DIR] [--seed N] [--limit SECONDS] [--game-text-box] [--keep-home] [--check-layout]");
				Console.WriteLine("ScreenRunner --serve OUTPUT_FOLDER [options]: takes commands on stdin, one per line (see Serve)");
				return 2;
			}

			string script = args[0];
			outputFolder = args[1];
			string? data = Option(args, "--data");
			string? art = Option(args, "--art");
			string seed = Option(args, "--seed") ?? "1234";
			timeLimit = double.Parse(Option(args, "--limit") ?? "20", System.Globalization.CultureInfo.InvariantCulture);

			// --game-text-box: type names into the game's own text box (with 'type' and 'key' commands), as the browser does
			TextBoxDialogues.UseGameTextBox = args.Contains("--game-text-box");

			// --check-layout: the game reports text it draws badly (cut off, off the screen, hard to read) and missing pictures
			TestProbe.CheckLayout = args.Contains("--check-layout");

			// --replace-originals: draw the replacement art even where the original game's pictures are there
			// (the browser has only the replacement art, so the suite's comparison with it uses this)
			OpenCiv1.Graphics.CustomAssets.ReplaceOriginals = args.Contains("--replace-originals");

			Directory.CreateDirectory(outputFolder);
			logFile = new StreamWriter(Path.Combine(outputFolder, "log.txt")) { AutoFlush = true };

			// a home folder of its own, so saves and settings never touch the player's own ones
			string home = Path.Combine(outputFolder, "home");
			// --keep-home: keep the saved games of an earlier run (the suite restarts the game this way)
			if (Directory.Exists(home) && !args.Contains("--keep-home"))
			{
				Directory.Delete(home, true);
			}

			string customAssets = Path.Combine(home, "Games", "OpenCiv1", CustomAssets.FolderName);
			Directory.CreateDirectory(customAssets);

			if (art != null)
			{
				foreach (string file in Directory.GetFiles(art, "*.png"))
				{
					File.Copy(file, Path.Combine(customAssets, Path.GetFileName(file)), true);
				}
			}

			Environment.SetEnvironmentVariable("HOME", Path.GetFullPath(home));
			Environment.SetEnvironmentVariable("USERPROFILE", Path.GetFullPath(home));
			Environment.SetEnvironmentVariable("OPENCIV1_SEED", seed);

			if (data != null)
			{
				Environment.SetEnvironmentVariable("OPENCIV1_DATA", Path.GetFullPath(data));
			}

			Log($"data '{OpenCiv1Game.ResourcePath}', home '{OpenCiv1Game.MainPath}', seed {seed}");

			game = new OpenCiv1Game(null!);
			Thread gameThread = new Thread(() =>
			{
				try
				{
					game.Start();
				}
				catch (ApplicationExitException)
				{
				}
				catch (Exception e)
				{
					gameException = e;
				}

				gameEnded = true;
			})
			{
				Name = "Game",
				IsBackground = true
			};
			gameThread.Start();

			if (script == "--serve")
				return Serve();

			int lineNumber = 0;
			string? failure = null;

			foreach (string rawLine in File.ReadAllLines(script))
			{
				lineNumber++;
				string line = rawLine.Trim();

				if (line.Length == 0 || line.StartsWith('#'))
					continue;

				failure = RunCommand(line);

				if (failure == null && gameException != null)
				{
					failure = $"the game stopped with an error: {gameException}";
				}

				if (failure != null)
				{
					failure = $"line {lineNumber} '{line}': {failure}";
					break;
				}
			}

			if (failure != null)
			{
				Snap("FAILED", false);
				Log($"FAILED at {failure}");
				Console.WriteLine($"FAILED at {failure}");
				game.OnApplicationExit();
				return 1;
			}

			Log("PASSED");
			Console.WriteLine($"PASSED ({outputFolder})");
			game.OnApplicationExit();
			return 0;
		}

		/// <summary>
		/// Serve mode, for the test suite (tests/BrowserSuite/suite.py --engine desktop): reads one command per line
		/// from stdin and answers each with one line that starts with "@@ ". It does not wait for the game: the suite waits on the state.
		/// <list type="bullet">
		/// <item>state: the game's state as JSON (the same as the browser publishes)</item>
		/// <item>key CODE: queues a key, in the game's own code (a number)</item>
		/// <item>click X Y, rclick X Y: a mouse click at game coordinates</item>
		/// <item>hover X Y: the pointer moves to game coordinates, no button pressed</item>
		/// <item>snap PATH: saves the screen as a PNG (with the hi-res artwork when it is on)</item>
		/// <item>screen PATH: saves the 320 x 200 screen as raw RGB bytes</item>
		/// <item>layout: the layout problems and missing pictures found since the last time, as JSON (with --check-layout)</item>
		/// <item>quit</item>
		/// </list>
		/// </summary>
		private static int Serve()
		{
			long changes = 0;
			bool serving = true;

			// counts the screen changes, as the browser counts the frames it shows
			Thread watcher = new Thread(() =>
			{
				while (serving)
				{
					if (ScreenModified())
					{
						Interlocked.Increment(ref changes);
					}

					Thread.Sleep(20);
				}
			})
			{
				IsBackground = true
			};
			watcher.Start();

			string? line;

			while ((line = Console.ReadLine()) != null)
			{
				string[] parts = line.Trim().Split(' ', 2, StringSplitOptions.TrimEntries);
				string argument = parts.Length > 1 ? parts[1] : "";
				string answer = "ok";

				try
				{
					switch (parts[0])
					{
						case "state":
							answer = TestProbe.DescribeState(game!, !gameEnded, Interlocked.Read(ref changes), gameException);
							break;

						case "key":
							lock (OpenCiv1Game.KeyboardAndMouseLock)
							{
								game!.Keys.Enqueue(int.Parse(argument, System.Globalization.CultureInfo.InvariantCulture));
							}

							break;

						case "click":
						case "rclick":
							string[] xy = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
							GPoint point = new GPoint(int.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), int.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture));

							lock (OpenCiv1Game.KeyboardAndMouseLock)
							{
								game!.MouseEvents.Add(new MouseEvent(point, parts[0] == "click" ? MouseButtonsEnum.Left : MouseButtonsEnum.Right));
								game.MouseEvents.Add(new MouseEvent(point, MouseButtonsEnum.None));
							}

							break;

						case "snap":
							answer = SnapTo(argument, true) ?? "ok";
							break;

						case "layout":
							answer = TestProbe.TakeLayoutReport();
							break;

						case "screen":
							byte[]? rgb = TestProbe.ScreenRgb(game!);

							if (rgb == null)
							{
								answer = "no screen yet";
							}
							else
							{
								File.WriteAllBytes(argument, rgb);
							}

							break;

						case "pixel":
							// pixel X Y: the palette index there and the colour it has, on screen 0
							string[] at = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
							answer = TestProbe.DescribePixel(game!, int.Parse(at[0], System.Globalization.CultureInfo.InvariantCulture), int.Parse(at[1], System.Globalization.CultureInfo.InvariantCulture));
							break;

						case "quit":
							serving = false;
							Console.WriteLine("@@ ok");
							game!.OnApplicationExit();
							return 0;

						case "hover":
							string[] to = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);

							lock (OpenCiv1Game.KeyboardAndMouseLock)
							{
								game!.MouseEvents.Add(new MouseEvent(new GPoint(int.Parse(to[0], System.Globalization.CultureInfo.InvariantCulture),
									int.Parse(to[1], System.Globalization.CultureInfo.InvariantCulture)), MouseButtonsEnum.None));
							}

							break;

						default:
							// the commands that change the game (TestProbe.RunGameCommand)
							answer = TestProbe.RunGameCommand(game!, parts[0], argument) ?? $"unknown command '{parts[0]}'";
							break;
					}
				}
				catch (Exception e)
				{
					answer = $"error: {e.Message}";
				}

				// marked, as the game can write to the console too
				Console.WriteLine("@@ " + answer);
			}

			serving = false;
			game!.OnApplicationExit();

			return 0;
		}

		/// <summary>The answer for the next dialog box (set with the script's 'answer' command).</summary>
		internal static string? TakeAnswer()
		{
			lock (answers)
			{
				return answers.Count > 0 ? answers.Dequeue() : null;
			}
		}

		internal static void Log(string text)
		{
			lock (logLock)
			{
				logFile?.WriteLine(text);
			}
		}

		private static string? Option(string[] args, string name)
		{
			int i = Array.IndexOf(args, name);

			return (i >= 0 && i + 1 < args.Length) ? args[i + 1] : null;
		}

		private static string? RunCommand(string line)
		{
			string[] parts = line.Split(' ', 2, StringSplitOptions.TrimEntries);
			string argument = parts.Length > 1 ? parts[1] : "";

			Log($"> {line}");

			switch (parts[0].ToLowerInvariant())
			{
				case "key":
					string[] keyParts = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
					int count = (keyParts.Length > 1 && keyParts[1].StartsWith('x')) ? int.Parse(keyParts[1][1..], System.Globalization.CultureInfo.InvariantCulture) : 1;
					int? code = KeyCode(keyParts[0]);

					if (code == null)
						return $"unknown key '{keyParts[0]}'";

					for (int i = 0; i < count; i++)
					{
						string? keyFailure = SendKey(code.Value);

						if (keyFailure != null)
							return keyFailure;
					}

					return null;

				case "type":
					foreach (char c in argument)
					{
						string? typeFailure = SendKey(c);

						if (typeFailure != null)
							return typeFailure;
					}

					return null;

				case "click":
				case "rclick":
					string[] xy = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
					GPoint point = new GPoint(int.Parse(xy[0], System.Globalization.CultureInfo.InvariantCulture), int.Parse(xy[1], System.Globalization.CultureInfo.InvariantCulture));
					MouseButtonsEnum button = parts[0] == "click" ? MouseButtonsEnum.Left : MouseButtonsEnum.Right;

					lock (OpenCiv1Game.KeyboardAndMouseLock)
					{
						game!.MouseEvents.Add(new MouseEvent(point, button));
						game.MouseEvents.Add(new MouseEvent(point, MouseButtonsEnum.None));
					}

					return Settle("click");

				case "hover":
					string[] at2 = argument.Split(' ', StringSplitOptions.RemoveEmptyEntries);
					GPoint pointer = new GPoint(int.Parse(at2[0], System.Globalization.CultureInfo.InvariantCulture), int.Parse(at2[1], System.Globalization.CultureInfo.InvariantCulture));

					lock (OpenCiv1Game.KeyboardAndMouseLock)
					{
						game!.MouseEvents.Add(new MouseEvent(pointer, MouseButtonsEnum.None));
					}

					return Settle("hover");

				case "answer":
					lock (answers)
					{
						answers.Enqueue(argument);
					}

					return null;

				case "wait":
					Thread.Sleep(TimeSpan.FromSeconds(double.Parse(argument, System.Globalization.CultureInfo.InvariantCulture)));
					return null;

				case "settle":
					return Settle("settle");

				case "menu":
					// menu TEXT: waits until the game shows a menu whose text contains TEXT
					for (DateTime end = DateTime.Now.AddSeconds(timeLimit); DateTime.Now < end; Thread.Sleep(50))
					{
						if (TestProbe.Menu.Contains(argument, StringComparison.OrdinalIgnoreCase))
							return Settle("menu");
					}

					return $"no menu with '{argument}' within {timeLimit} seconds (menu: '{TestProbe.Menu.Split('\n')[0]}')";

				case "snap":
					return Snap(argument, false);

				case "snaphi":
					return Snap(argument, true);

				default:
					return $"unknown command '{parts[0]}'";
			}
		}

		private static string? SendKey(int code)
		{
			lock (OpenCiv1Game.KeyboardAndMouseLock)
			{
				game!.Keys.Enqueue(code);
			}

			return Settle($"key 0x{code:x}");
		}

		/// <summary>
		/// Waits until the game has taken all input and its screen has not changed for a moment.
		/// Not taking the input within the time limit is a freeze; a screen that keeps moving (an animation) is not.
		/// </summary>
		private static string? Settle(string what)
		{
			Stopwatch time = Stopwatch.StartNew();
			Stopwatch still = Stopwatch.StartNew();
			bool inputTaken = false;

			while (time.Elapsed.TotalSeconds < timeLimit)
			{
				if (gameException != null)
					return $"the game stopped with an error: {gameException}";

				if (gameEnded)
					return "the game ended";

				lock (OpenCiv1Game.KeyboardAndMouseLock)
				{
					inputTaken = game!.Keys.Count == 0 && game.MouseEvents.Count == 0;
				}

				if (ScreenModified())
				{
					still.Restart();
				}

				if (inputTaken && still.ElapsedMilliseconds > 400)
					return null;

				Thread.Sleep(20);
			}

			return inputTaken ? null : $"the game did not take the input ({what}) within {timeLimit} seconds: frozen";
		}

		private static bool ScreenModified()
		{
			if (!game!.Graphics.Screens.ContainsKey(0))
				return false;

			lock (OpenCiv1Game.GraphicsLock)
			{
				GBitmap screen = game.Graphics.Screens.GetValueByKey(0);
				bool modified = screen.Modified;
				screen.Modified = false;

				return modified;
			}
		}

		/// <summary>Saves the game's screen as NAME.png: 320 x 200 (352 x 200 with the wide map view), or 4 times that with the hi-res artwork.</summary>
		private static string? Snap(string name, bool hiRes)
		{
			string? failure = SnapTo(Path.Combine(outputFolder, name + ".png"), hiRes);

			if (failure == null)
			{
				Log($"snap {name}");
			}

			return failure;
		}

		private static string? SnapTo(string path, bool hiRes)
		{
			if (!game!.Graphics.Screens.ContainsKey(0))
				return "no screen yet";

			int width, height;
			uint[] pixels;

			lock (OpenCiv1Game.GraphicsLock)
			{
				GBitmap screen = game.Graphics.Screens.GetValueByKey(0);

				if (hiRes && CustomAssets.HiResEnabled)
				{
					width = screen.Width * GBitmap.HiResScale;
					height = 200 * GBitmap.HiResScale;
					pixels = new uint[width * height];
					screen.RenderHiRes(pixels, width, 0, 0);
				}
				else
				{
					width = screen.Width;
					height = screen.Height;
					pixels = new uint[width * height];

					for (int i = 0; i < pixels.Length; i++)
					{
						Avalonia.Media.Color color = screen.Palette[screen.Pixels[i]];
						pixels[i] = ((uint)color.R << 16) | ((uint)color.G << 8) | color.B;
					}
				}
			}

			WritePng(path, pixels, width, height);

			return null;
		}

		private static void WritePng(string path, uint[] pixels, int width, int height)
		{
			using MemoryStream raw = new MemoryStream();

			using (ZLibStream deflate = new ZLibStream(raw, CompressionLevel.Fastest, true))
			{
				byte[] row = new byte[(width * 3) + 1];

				for (int y = 0; y < height; y++)
				{
					for (int x = 0; x < width; x++)
					{
						uint p = pixels[(y * width) + x];
						row[1 + (x * 3)] = (byte)(p >> 16);
						row[2 + (x * 3)] = (byte)(p >> 8);
						row[3 + (x * 3)] = (byte)p;
					}

					deflate.Write(row);
				}
			}

			using FileStream file = File.Create(path);
			file.Write(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10 });

			byte[] header = new byte[13];
			WriteUInt32(header, 0, (uint)width);
			WriteUInt32(header, 4, (uint)height);
			header[8] = 8;
			header[9] = 2;
			WriteChunk(file, "IHDR", header);
			WriteChunk(file, "IDAT", raw.ToArray());
			WriteChunk(file, "IEND", Array.Empty<byte>());
		}

		private static void WriteChunk(Stream stream, string type, byte[] data)
		{
			byte[] length = new byte[4];
			WriteUInt32(length, 0, (uint)data.Length);
			stream.Write(length);

			byte[] typeAndData = new byte[4 + data.Length];
			System.Text.Encoding.ASCII.GetBytes(type, 0, 4, typeAndData, 0);
			data.CopyTo(typeAndData, 4);
			stream.Write(typeAndData);

			byte[] crc = new byte[4];
			WriteUInt32(crc, 0, Crc32(typeAndData));
			stream.Write(crc);
		}

		private static void WriteUInt32(byte[] target, int offset, uint value)
		{
			target[offset] = (byte)(value >> 24);
			target[offset + 1] = (byte)(value >> 16);
			target[offset + 2] = (byte)(value >> 8);
			target[offset + 3] = (byte)value;
		}

		private static uint Crc32(byte[] data)
		{
			uint crc = 0xffffffff;

			foreach (byte b in data)
			{
				crc ^= b;

				for (int k = 0; k < 8; k++)
				{
					crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xedb88320 : crc >> 1;
				}
			}

			return ~crc;
		}

		/// <summary>The game's key codes, as the desktop window sends them.</summary>
		private static int? KeyCode(string name)
		{
			Dictionary<string, int> keys = new(StringComparer.OrdinalIgnoreCase)
			{
				["Enter"] = 13, ["Esc"] = 0x1b, ["Backspace"] = 8, ["Space"] = ' ',
				["Down"] = 0x5000, ["Left"] = 0x4b00, ["Right"] = 0x4d00, ["Up"] = 0x4800,
				["Home"] = 0x4700, ["End"] = 0x4f00, ["PgUp"] = 0x4900, ["PgDn"] = 0x5100,
				["Shift+Down"] = 0x5032, ["Shift+Left"] = 0x4b34, ["Shift+Right"] = 0x4d36, ["Shift+Up"] = 0x4838,
				["Shift+Home"] = 0x4737, ["Shift+End"] = 0x4f31, ["Shift+PgUp"] = 0x4939, ["Shift+PgDn"] = 0x5133,
				["Alt+A"] = 0x1e00, ["Alt+D"] = 0x2000, ["Alt+E"] = 0x2e00, ["Alt+F"] = 0x2001, ["Alt+G"] = 0x2200,
				["Alt+H"] = 0x2300, ["Alt+M"] = 0x3200, ["Alt+O"] = 0x1800, ["Alt+Q"] = 0x1000, ["Alt+R"] = 0x1300,
				["Alt+V"] = 0x2f00, ["Alt+W"] = 0x1100
			};

			for (int i = 1; i <= 10; i++)
			{
				keys[$"F{i}"] = 0x3a00 + (i << 8);
			}

			if (keys.TryGetValue(name, out int code))
				return code;

			return name.Length == 1 ? name[0] : null;
		}
	}
}
