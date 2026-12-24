using IRB.RNG;

namespace OpenCiv1.Bots
{
	/// <summary>
	/// Makes every decision by chance: the bottom of the scale in the arena. Any bot worth having beats it easily.
	/// </summary>
	public class RandomBot : IBot
	{
		// its own random numbers, so that the game's stay the same whatever the bot does
		private readonly MT19937 random = new(1);

		public string Name => "random";

		public void StartTurn(GameView view)
		{
		}

		public int MoveUnit(GameView view, int unitID)
		{
			if (view.MyUnit(unitID).Type == UnitTypeEnum.Settler && this.random.Next(4) == 0)
				return UnitOrder.BuildCity;

			int direction = this.random.Next(9);

			return direction == 0 ? UnitOrder.Skip : direction;
		}

		public int ChooseProduction(GameView view, int cityID, int[] options) => Any(options);

		public int ChooseTechnology(GameView view, int[] options) => Any(options);

		public (int Tax, int Science) ChooseRates(GameView view)
		{
			int tax = this.random.Next(11);

			return (tax, 10 - tax);
		}

		private int Any(int[] options) => options.Length == 0 ? ClassicBot.Classic : options[this.random.Next(options.Length)];
	}
}
