using IRB.RNG;
using Xunit;

namespace OpenCiv1.Tests
{
	public class RandomTests
	{
		[Fact]
		public void TheSameSeedGivesTheSameNumbers()
		{
			// the test suites replay games from a seed (OPENCIV1_SEED)
			MT19937 first = new MT19937(1234);
			MT19937 second = new MT19937(1234);

			for (int i = 0; i < 1000; i++)
			{
				Assert.Equal(first.Next(100), second.Next(100));
			}
		}

		[Fact]
		public void NumbersStayInRange()
		{
			MT19937 random = new MT19937(5);

			for (int i = 0; i < 10000; i++)
			{
				Assert.InRange(random.Next(7), 0, 6);
			}
		}
	}
}
