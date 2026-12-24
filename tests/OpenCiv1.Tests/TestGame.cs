using System.Runtime.CompilerServices;

namespace OpenCiv1.Tests
{
	/// <summary>
	/// The game for the tests: no original files (an empty data folder) and a home folder of its own, so the tests
	/// never read or change the player's games. Set up before anything touches OpenCiv1Game, whose paths are fixed once.
	/// </summary>
	internal static class TestGame
	{
		public static readonly string Folder = Path.Combine(Path.GetTempPath(), $"openciv1-tests-{Environment.ProcessId}");

		[ModuleInitializer]
		internal static void SetUp()
		{
			string data = Path.Combine(Folder, "data");
			string home = Path.Combine(Folder, "home");
			Directory.CreateDirectory(data);
			Directory.CreateDirectory(home);
			Environment.SetEnvironmentVariable("OPENCIV1_DATA", data);
			Environment.SetEnvironmentVariable("HOME", home);
			Environment.SetEnvironmentVariable("USERPROFILE", home);
			Environment.SetEnvironmentVariable("OPENCIV1_SEED", "1");
		}

		private static OpenCiv1Game? game;

		/// <summary>One game object for the tests that only call its functions (not started).</summary>
		public static OpenCiv1Game Game => game ??= new OpenCiv1Game(null!);
	}
}
