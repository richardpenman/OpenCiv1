using System.IO.Compression;
using System.Text.RegularExpressions;

namespace OpenCiv1
{
	/// <summary>
	/// The player's copy of the original game: looks for it where it usually is, reads it from a folder or a zip, and keeps
	/// the files the game uses in a folder of its own (MainPath/Original), so the player has to move no files. Files in the
	/// resource folder (next to the program) come first, as before.
	/// </summary>
	public static class OriginalFiles
	{
		public const string FolderName = "Original";

		// every picture and palette, and the texts the game reads: not the programs, the sounds or saved games
		private static readonly Regex wanted = new("^([A-Z0-9_]{1,8}\\.(PIC|PAL)|(BLURB[0-4]|CREDITS|ERROR|HELP|INTRO3?|KING|PRODUCE|STORY)\\.TXT)$",
			RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

		// the pictures of the map and the units: a folder without them is not the original game
		private static readonly string[] needed = ["TER257.PIC", "SP257.PIC"];

		// (the largest is about 40 KB)
		private const int MaximumSize = 1000000;
		private const int MaximumFolders = 2000;

		private static readonly string[] usualNames = ["Civ", "Civ1", "Civilization", "Civilization1", "Civiliz", "Sid Meier's Civilization"];
		private static readonly string[] usualParents = ["", "MPS", "MicroProse", "Dos", "Games", "DosGames", "DosBox", "Documents"];

		private static readonly EnumerationOptions listing = new() { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System };
		private static Dictionary<string, string>? known;

		public static string Folder => Path.Combine(OpenCiv1Game.MainPath, FolderName);

		/// <summary>
		/// The path of a file of the original game: in the resource folder, in any case of its name, or in our own copy. A file that
		/// is in neither has the path it would have in the resource folder.
		/// </summary>
		public static string PathOf(string name)
		{
			name = OpenCiv1Game.GetDOSFileName(name);
			string path = $"{OpenCiv1Game.ResourcePath}{name}";

			if (File.Exists(path))
				return path;

			Dictionary<string, string> files = known ??= FindKnown();

			return files.TryGetValue(name, out string? found) ? found : path;
		}

		private static Dictionary<string, string> FindKnown()
		{
			Dictionary<string, string> files = new(StringComparer.OrdinalIgnoreCase);

			foreach (string folder in new[] { OpenCiv1Game.ResourcePath, Folder })
			{
				if (!Directory.Exists(folder))
					continue;

				foreach (string file in Directory.EnumerateFiles(folder, "*", listing))
				{
					if (wanted.IsMatch(Path.GetFileName(file)))
						files.TryAdd(Path.GetFileName(file), file);
				}
			}

			return files;
		}

		/// <summary>
		/// Looks for the original game where it usually is: in the usual folders of each drive and of the player's home, and in
		/// Downloads and on the desktop, in zips too. Returns its folder or zip, or null.
		/// </summary>
		public static string? Search()
		{
			string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			List<string> roots = [home];

			if (OperatingSystem.IsWindows())
			{
				foreach (DriveInfo drive in DriveInfo.GetDrives())
				{
					if (drive.DriveType is DriveType.Fixed or DriveType.CDRom && drive.IsReady)
						roots.Add(drive.RootDirectory.FullName);
				}
			}
			else
			{
				roots.Add(Path.Combine(home, ".wine", "drive_c"));
			}

			foreach (string root in roots)
			{
				foreach (string parent in usualParents)
				{
					string folder = Path.Combine(root, parent);

					foreach (string child in List(folder, true).Where(f => usualNames.Contains(Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)))
					{
						if (GameFolder(child, 2) != null)
							return child;
					}
				}
			}

			foreach (string parent in new[] { "Downloads", "Desktop", "Games", "Dos", "" })
			{
				string folder = Path.Combine(home, parent);

				foreach (string item in List(folder, true).Concat(List(folder, false)).Where(f => Path.GetFileName(f).Contains("civ", StringComparison.OrdinalIgnoreCase)))
				{
					if (Directory.Exists(item) ? GameFolder(item, 2) != null : IsGameZip(item))
						return item;
				}
			}

			return null;
		}

		/// <summary>
		/// Copies the original game's files from a folder, one with the game in a folder or zip inside it, or a zip, into our own
		/// folder, in place of an earlier copy. Returns their number; throws InvalidDataException when the game is not there.
		/// </summary>
		public static int Import(string source) => Import(source, Folder);

		internal static int Import(string source, string destination)
		{
			Dictionary<string, byte[]> files = Read(source);

			foreach (string name in files.Where(f => !LooksRight(f.Key, f.Value)).Select(f => f.Key).ToList())
				files.Remove(name);

			if (!needed.All(files.ContainsKey))
				throw new InvalidDataException("The original game's pictures are not there.");

			// all of them first, so that a full disk leaves the earlier copy as it was
			string incoming = destination + ".new";

			if (Directory.Exists(incoming))
				Directory.Delete(incoming, true);

			Directory.CreateDirectory(incoming);

			foreach ((string name, byte[] data) in files)
				File.WriteAllBytes(Path.Combine(incoming, name), data);

			if (Directory.Exists(destination))
				Directory.Delete(destination, true);

			Directory.Move(incoming, destination);
			known = null;

			return files.Count;
		}

		private static Dictionary<string, byte[]> Read(string source)
		{
			if (File.Exists(source))
				return ReadZip(source);

			Dictionary<string, byte[]> files = new(StringComparer.Ordinal);
			string? folder = GameFolder(source, 3);

			if (folder == null)
			{
				string? zip = List(source, false).FirstOrDefault(IsGameZip);

				return (zip != null) ? ReadZip(zip) : files;
			}

			foreach (string file in List(folder, false))
			{
				string name = Path.GetFileName(file).ToUpperInvariant();

				if (wanted.IsMatch(name) && new FileInfo(file).Length <= MaximumSize)
					files[name] = File.ReadAllBytes(file);
			}

			return files;
		}

		private static Dictionary<string, byte[]> ReadZip(string path)
		{
			Dictionary<string, byte[]> files = new(StringComparer.Ordinal);
			using ZipArchive zip = ZipFile.OpenRead(path);
			string? folder = GameFolderIn(zip);

			foreach (ZipArchiveEntry entry in zip.Entries)
			{
				string name = NameOf(entry).ToUpperInvariant();

				if (folder == null || FolderOf(entry) != folder || !wanted.IsMatch(name) || entry.Length > MaximumSize)
					continue;

				// (no more than the size the zip gives, whatever is packed)
				byte[] data = new byte[entry.Length];
				using Stream stream = entry.Open();
				stream.ReadExactly(data);
				files[name] = data;
			}

			return files;
		}

		private static bool IsGameZip(string path)
		{
			if (!Path.GetExtension(path).Equals(".zip", StringComparison.OrdinalIgnoreCase))
				return false;

			try
			{
				using ZipArchive zip = ZipFile.OpenRead(path);

				return GameFolderIn(zip) != null;
			}
			catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
			{
				return false;
			}
		}

		private static string? GameFolderIn(ZipArchive zip) => zip.Entries.GroupBy(FolderOf).FirstOrDefault(
			folder => needed.All(name => folder.Any(entry => NameOf(entry).Equals(name, StringComparison.OrdinalIgnoreCase))))?.Key;

		// (zips made on Windows long ago may have \ between folders)
		private static string NameOf(ZipArchiveEntry entry) => entry.FullName[(entry.FullName.LastIndexOfAny(['/', '\\']) + 1)..];

		private static string FolderOf(ZipArchiveEntry entry) => entry.FullName[..(entry.FullName.LastIndexOfAny(['/', '\\']) + 1)];

		/// <summary>The folder with the game's pictures: this one, or one inside it, at most so many levels down</summary>
		private static string? GameFolder(string start, int levels)
		{
			Queue<(string Folder, int Levels)> folders = new();
			folders.Enqueue((start, levels));

			for (int seen = 0; seen < MaximumFolders && folders.TryDequeue(out (string Folder, int Levels) next); seen++)
			{
				if (needed.All(name => List(next.Folder, false).Any(f => Path.GetFileName(f).Equals(name, StringComparison.OrdinalIgnoreCase))))
					return next.Folder;

				if (next.Levels > 0)
				{
					foreach (string folder in List(next.Folder, true))
						folders.Enqueue((folder, next.Levels - 1));
				}
			}

			return null;
		}

		private static List<string> List(string folder, bool folders)
		{
			try
			{
				return !Directory.Exists(folder) ? [] : (folders ? Directory.EnumerateDirectories(folder, "*", listing) :
					Directory.EnumerateFiles(folder, "*", listing)).ToList();
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
				return [];
			}
		}

		// a picture or palette starts with a block of two characters, such as "E0", "X1" or "M0"
		private static bool LooksRight(string name, byte[] data) => data.Length > 2 && (name.EndsWith(".TXT", StringComparison.Ordinal) ||
			((data[0] is (byte)'E' or (byte)'M' or (byte)'X') && (data[1] is (byte)'0' or (byte)'1')));
	}
}
