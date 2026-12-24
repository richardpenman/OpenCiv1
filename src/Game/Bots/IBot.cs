namespace OpenCiv1.Bots
{
	/// <summary>
	/// Plays a computer civilization: the game asks it for each decision, and carries the answer out by its own rules.
	/// Derive from <see cref="ClassicBot"/> to change some decisions and leave the rest to the original's AI.
	/// Set one with <see cref="OpenCiv1Game.Bots"/>; without one, the original's AI decides.
	/// </summary>
	public interface IBot
	{
		string Name { get; }

		/// <summary>The bot's turn begins (its cities have grown and produced; its units have not moved yet).</summary>
		void StartTurn(GameView view);

		/// <summary>
		/// The order for a unit that can move: one of <see cref="UnitOrder"/>, or a direction from 1 to 8 (1 up, then clockwise).
		/// Asked again until the unit has no moves left; after 5 orders that change nothing, the unit is skipped for the turn.
		/// </summary>
		int MoveUnit(GameView view, int unitID);

		/// <summary>What a city builds next, one of the options: a UnitTypeEnum number, or minus an improvement's number.</summary>
		int ChooseProduction(GameView view, int cityID, int[] options);

		/// <summary>The technology the civilization has just gained, one of the options (TechnologyAdvanceEnum numbers).</summary>
		int ChooseTechnology(GameView view, int[] options);

		/// <summary>The tax and science rates, in tenths; the rest goes to luxuries.</summary>
		(int Tax, int Science) ChooseRates(GameView view);
	}

	/// <summary>The orders a unit takes besides a direction (the keys a player would press).</summary>
	public static class UnitOrder
	{
		public const int None = 0;
		public const int Skip = ' ';
		public const int BuildCity = 'b';
		public const int Fortify = 'f';
		public const int GoHome = 'h';
		public const int Irrigate = 'i';
		public const int Mine = 'm';
		public const int CleanPollution = 'p';
		public const int BuildRoad = 'r';
		public const int Sentry = 's';
		public const int Unload = 'u';
		public const int Pillage = 'P';
		public const int Disband = 'D';
	}
}
