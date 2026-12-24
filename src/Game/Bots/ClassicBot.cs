namespace OpenCiv1.Bots
{
	/// <summary>
	/// The original game's AI, as a bot. Every answer is <see cref="Classic"/>: the game then decides as it always has,
	/// with the same random numbers. A bot derived from this one overrides only the decisions it makes better.
	/// </summary>
	public class ClassicBot : IBot
	{
		/// <summary>The answer that leaves a decision to the original's AI.</summary>
		public const int Classic = int.MinValue;

		public virtual string Name => "classic";

		public virtual void StartTurn(GameView view)
		{
		}

		public virtual int MoveUnit(GameView view, int unitID) => Classic;

		public virtual int ChooseProduction(GameView view, int cityID, int[] options) => Classic;

		public virtual int ChooseTechnology(GameView view, int[] options) => Classic;

		public virtual (int Tax, int Science) ChooseRates(GameView view) => (Classic, Classic);
	}
}
