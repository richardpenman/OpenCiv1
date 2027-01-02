using System.IO.Compression;
using Xunit;

namespace OpenCiv1.Tests
{
	/// <summary>
	/// The player's copy of the original game (OriginalFiles): taken from a folder or a zip. The files here are stand-ins of our own.
	/// </summary>
	public class OriginalFilesTests : IDisposable
	{
		private readonly string folder = Path.Combine(Path.GetTempPath(), $"originals-{Guid.NewGuid():N}");
		// (never the player's own copy)
		private string Copy => Path.Combine(this.folder, "copy");

		private static readonly byte[] picture = [(byte)'X', (byte)'0', 0, 0];

		public OriginalFilesTests()
		{
			Directory.CreateDirectory(this.folder);
		}

		public void Dispose()
		{
			Directory.Delete(this.folder, true);

			GC.SuppressFinalize(this);
		}

		private string Game(string name, params string[] files)
		{
			string path = Path.Combine(this.folder, name);
			Directory.CreateDirectory(path);

			foreach (string file in files)
				File.WriteAllBytes(Path.Combine(path, file), picture);

			return path;
		}

		[Fact]
		public void AFolderInsideTheChosenOneIsFoundInAnyCase()
		{
			Game("games/civ", "ter257.pic", "Sp257.Pic", "KING.TXT", "civ.exe", "CIVIL0.SVE");

			Assert.Equal(3, OriginalFiles.Import(this.folder, this.Copy));
			Assert.Equal(["KING.TXT", "SP257.PIC", "TER257.PIC"], Directory.GetFiles(this.Copy).Select(Path.GetFileName).Order());
		}

		[Fact]
		public void AZipWorksAlsoInsideTheChosenFolder()
		{
			string zip = Path.Combine(this.folder, "Civilization.ZIP");
			ZipFile.CreateFromDirectory(Game("civ", "TER257.PIC", "SP257.PIC"), zip, CompressionLevel.Optimal, true);
			Directory.Delete(Path.Combine(this.folder, "civ"), true);

			Assert.Equal(2, OriginalFiles.Import(zip, this.Copy));
			Directory.Delete(this.Copy, true);
			Assert.Equal(2, OriginalFiles.Import(this.folder, this.Copy));
		}

		[Fact]
		public void AnotherFolderChangesNothing()
		{
			OriginalFiles.Import(Game("civ", "TER257.PIC", "SP257.PIC"), this.Copy);

			Assert.Throws<InvalidDataException>(() => OriginalFiles.Import(Game("other", "TER257.PIC", "READ.ME"), this.Copy));
			Assert.True(File.Exists(Path.Combine(this.Copy, "SP257.PIC")));
		}
	}
}
