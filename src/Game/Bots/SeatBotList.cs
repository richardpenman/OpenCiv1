using OpenCiv1.Bots.Protocol;
using System;

namespace OpenCiv1.Bots
{
	/// <summary>The bots that can take the human player's seat, by name.</summary>
	public static class SeatBotList
	{
		public static readonly string[] Names = { "strategist" };

		public static ISeatBot Create(string name) => name switch
		{
			"strategist" => new Strategist(),
			_ => throw new ArgumentException($"No bot for the human's seat is called '{name}'. The bots are: {string.Join(", ", Names)}")
		};
	}
}
