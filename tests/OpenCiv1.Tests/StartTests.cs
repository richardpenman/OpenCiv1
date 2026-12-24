using Xunit;

namespace OpenCiv1.Tests
{
	public class StartTests
	{
		/// <summary>
		/// The map, unit and terrain pictures are the files the game cannot run without (from the original game or the
		/// replacement art). Without them it stops at once and names the first one missing, before drawing anything.
		/// </summary>
		[Fact]
		public void WithoutTheMapPicturesTheGameNamesTheMissingFile()
		{
			OpenCiv1Game game = new OpenCiv1Game(null!);

			ResourceMissingException error = Assert.Throws<ResourceMissingException>(game.Start);

			Assert.Contains("MAP.PIC", error.Message, StringComparison.Ordinal);
		}
	}
}
