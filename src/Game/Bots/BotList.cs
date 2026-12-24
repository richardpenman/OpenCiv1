using System;

namespace OpenCiv1.Bots
{
	/// <summary>The bots that can be chosen by name. Add a new bot here.</summary>
	public static class BotList
	{
		public static readonly string[] Names = { "classic", "random", "builder" };

		/// <summary>A new bot for one civilization.</summary>
		public static IBot Create(string name) => name switch
		{
			"classic" => new ClassicBot(),
			"random" => new RandomBot(),
			"builder" => new BuilderBot(),
			_ => throw new ArgumentException($"No bot is called '{name}'. The bots are: {string.Join(", ", Names)}")
		};
	}
}
