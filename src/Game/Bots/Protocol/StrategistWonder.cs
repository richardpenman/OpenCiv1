using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenCiv1.Bots.Protocol
{
	/// <summary>The strategist's great work: J.S. Bach's Cathedral makes two citizens fewer unhappy in every city on its land, so
	/// an empire of many small cities builds it together, with caravans.</summary>
	public partial class Strategist
	{
		private static readonly bool GreatWorks = Environment.GetEnvironmentVariable("BAC") != "0";
		private static readonly int GreatWorkCities = int.Parse(Environment.GetEnvironmentVariable("BAN") ?? "8");
		private const string GreatWork = "J.S.Bach's Cathedral";
		private static readonly string[] GreatWorkPlan = ["Ceremonial Burial", "Mysticism", "Philosophy", "Religion", "Bronze Working", "Currency", "Trade"];

		private int greatWorkCity = -1;

		/// <summary>The city that builds the great work: the most productive one on the land with the most cities</summary>
		private void PlanGreatWork()
		{
			if (!GreatWorks || ShipTime || this.turn.Cities.Count < GreatWorkCities)
			{
				this.greatWorkCity = -1;
				return;
			}

			int work = ImprovementID(GreatWork);

			if (this.turn.Cities.Find(c => c.Index == this.greatWorkCity)?.CanBuild.Improvements.Contains(work) == true)
				return;

			CityState? builder = this.turn.Cities.Where(c => c.CanBuild.Improvements.Contains(work))
				.GroupBy(c => this.world.Region[Place(c)]).OrderByDescending(g => g.Count()).FirstOrDefault()?.MaxBy(c => c.Shields * 4 - this.danger[Place(c)]);

			this.greatWorkCity = builder?.Index ?? -1;

			if (builder != null)
				Log?.Invoke($"great work: {builder.Name} begins, {builder.Shields} shields a turn");
		}

		/// <summary>What a city does for the great work, once it has its guard</summary>
		private (int? Unit, int? Improvement, string Why)? ForTheGreatWork(CityState city, UnitType[] units)
		{
			if (this.greatWorkCity < 0)
				return null;

			if (city.Index == this.greatWorkCity)
				return (null, ImprovementID(GreatWork), "great work");

			if (this.turn.Cities.Find(c => c.Index == this.greatWorkCity) is not CityState builder || units.FirstOrDefault(u => u.Role == 7) is not UnitType caravan ||
				city.Shields < 2 || this.world.Region[Place(city)] != this.world.Region[Place(builder)])
				return null;

			int coming = this.turn.Units.Count(u => TypeOf(u).Role == 7) + this.turn.Cities.Count(c => c.Index != city.Index && c.Building.UnitType == caravan.Id);
			int cost = this.hello.Improvements.First(i => i.Id == ImprovementID(GreatWork)).Cost;

			return builder.ShieldBox + coming * caravan.Cost < cost ? (caravan.Id, null, "caravan for the great work") : null;
		}
	}
}
