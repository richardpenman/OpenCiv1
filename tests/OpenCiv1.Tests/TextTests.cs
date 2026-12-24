using Xunit;

namespace OpenCiv1.Tests
{
	public class TextTests
	{
		private static string Wrap(string text, int width) => TestGame.Game.LanguageTools.F0_2f4d_0000_AdjustTextBlockWidth(text, width);

		[Fact]
		public void CaretEndsALine()
		{
			string wrapped = Wrap("'Teach our scholars Pottery,^and your little nation^may go on living.'", 30);

			// like the original, the '^' itself becomes a space at the end of its line
			Assert.Equal(new[] { "'Teach our scholars Pottery, ", "and your little nation ", "may go on living.'" },
				wrapped.TrimEnd('\n').Split('\n'));
		}

		[Fact]
		public void CaretInsideAWordKeepsTheHyphen()
		{
			// KING.TXT breaks words this way: "civil-^ization"
			string wrapped = Wrap("our great civil-^ization", 30);

			Assert.Equal(new[] { "our great civil- ", "ization" }, wrapped.TrimEnd('\n').Split('\n'));
		}

		[Fact]
		public void AnswersStayOnLinesOfTheirOwn()
		{
			string wrapped = Wrap("'Shall we trade?'^ 'No.'\n 'Agreed.'\n", 30);
			string[] lines = wrapped.TrimEnd('\n').Split('\n');

			Assert.Equal(3, lines.Length);
			Assert.Equal("'Shall we trade?' ", lines[0]);
			Assert.Equal(" 'No.'", lines[1]);
			Assert.Equal(" 'Agreed.'", lines[2]);
		}

		[Fact]
		public void LongTextWrapsAtTheWidth()
		{
			string wrapped = Wrap("one two three four five six seven eight nine ten", 12);

			foreach (string line in wrapped.TrimEnd('\n').Split('\n'))
			{
				Assert.True(line.TrimEnd().Length <= 12, $"'{line}' is longer than 12");
			}
		}
	}
}
