using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenCiv1.Bots
{
	/// <summary>
	/// Grows faster than the original's AI: its settlers found cities close together on the best land they can reach,
	/// each city keeps defenders at home and builds what pays off soonest, and research follows a plan.
	/// Its armies and ships move as the original's AI moves them.
	/// </summary>
	public class BuilderBot : ClassicBot
	{
		private const int CityDistance = 3;
		private const int SettlerRange = 14;

		public override string Name => "builder";

		private static readonly TechnologyAdvanceEnum[] ResearchPlan =
		{
			TechnologyAdvanceEnum.BronzeWorking, TechnologyAdvanceEnum.Alphabet, TechnologyAdvanceEnum.CeremonialBurial,
			TechnologyAdvanceEnum.CodeOfLaws, TechnologyAdvanceEnum.Monarchy, TechnologyAdvanceEnum.Currency,
			TechnologyAdvanceEnum.Writing, TechnologyAdvanceEnum.Trade, TechnologyAdvanceEnum.Masonry,
			TechnologyAdvanceEnum.Pottery, TechnologyAdvanceEnum.Mathematics, TechnologyAdvanceEnum.Construction,
			TechnologyAdvanceEnum.Philosophy, TechnologyAdvanceEnum.Banking, TechnologyAdvanceEnum.University,
			TechnologyAdvanceEnum.Gunpowder, TechnologyAdvanceEnum.Railroad,
			TechnologyAdvanceEnum.Industrialization, TechnologyAdvanceEnum.Conscription, TechnologyAdvanceEnum.Electricity,
			TechnologyAdvanceEnum.TheCorporation, TechnologyAdvanceEnum.Refining, TechnologyAdvanceEnum.Automobile,
			TechnologyAdvanceEnum.Computers, TechnologyAdvanceEnum.SpaceFlight, TechnologyAdvanceEnum.Plastics,
			TechnologyAdvanceEnum.Robotics
		};

		// what a city builds once it is safe, in order (improvement numbers)
		private const int Temple = 4, MarketPlace = 5, Library = 6, CityWalls = 8, Aqueduct = 9, Bank = 10, Cathedral = 11,
			University = 12, Colosseum = 14, Factory = 15;

		// where each settler is going, and the last order each unit was given (to see that it did nothing)
		private readonly Dictionary<int, (int X, int Y)> targets = new();
		private readonly Dictionary<int, (int X, int Y, int Moves)> last = new();
		private bool sitesLeft = true;

		public override void StartTurn(GameView view)
		{
			this.last.Clear();

			foreach (int id in this.targets.Keys.Where(id => view.MyUnit(id).Type != UnitTypeEnum.Settler).ToArray())
				this.targets.Remove(id);

			this.sitesLeft = view.MyCities.Any(c => FindSite(view, c.X, c.Y, -1) != null);
		}

		public override int MoveUnit(GameView view, int unitID)
		{
			UnitInfo unit = view.MyUnit(unitID);

			// asked again after an order that changed nothing: the original's AI may know better
			if (this.last.TryGetValue(unitID, out var before) && before == (unit.X, unit.Y, unit.RemainingMoves))
				return Classic;

			this.last[unitID] = (unit.X, unit.Y, unit.RemainingMoves);

			if (unit.Type == UnitTypeEnum.Settler)
				return MoveSettler(view, unit);

			if (IsDefender(view, unit.Type) && StaysHome(view, unit))
				return UnitOrder.Fortify;

			return Classic;
		}

		#region Settlers

		private int MoveSettler(GameView view, UnitInfo unit)
		{
			var site = FindSite(view, unit.X, unit.Y, unit.ID);

			if (site == null)
			{
				this.targets.Remove(unit.ID);
				return Classic;
			}

			this.targets[unit.ID] = (site.Value.X, site.Value.Y);

			return site.Value.Direction == 0 ? UnitOrder.BuildCity : site.Value.Direction;
		}

		/// <summary>
		/// The best place for a city a settler can walk to, and the first step there (0: it is here).
		/// </summary>
		private (int X, int Y, int Direction)? FindSite(GameView view, int startX, int startY, int unitID)
		{
			List<(int X, int Y)> cities = view.MyCities.Concat(view.OtherCities).Select(c => (c.X, c.Y)).ToList();
			cities.AddRange(this.targets.Where(t => t.Key != unitID).Select(t => t.Value));
			HashSet<(int, int)> blocked = new(view.OtherUnits.Select(u => (u.X, u.Y)));

			// a square's cost is the turns it takes to enter
			PriorityQueue<(int X, int Y, int First), int> open = new();
			HashSet<(int, int)> done = new();
			open.Enqueue((startX, startY, 0), 0);

			(int X, int Y, int Direction)? best = null;
			int bestValue = int.MinValue;

			while (open.TryDequeue(out var at, out int turns))
			{
				if (!done.Add((at.X, at.Y)))
					continue;

				int value = view.CitySiteScore(at.X, at.Y) * 3 - turns * 2;

				if (value > bestValue && IsSite(view, at.X, at.Y, cities))
				{
					best = (at.X, at.Y, at.First);
					bestValue = value;
				}

				for (int i = 1; i < 9 && turns < SettlerRange; i++)
				{
					(int stepX, int stepY) = view.Step(i);
					int x = GameView.WrapX(at.X + stepX), y = at.Y + stepY;

					if (!view.IsKnown(x, y) || blocked.Contains((x, y)))
						continue;

					TerrainTypeEnum terrain = view.Terrain(x, y);

					if (terrain != TerrainTypeEnum.Water)
						open.Enqueue((x, y, at.First == 0 ? i : at.First), turns + view.MoveCost(terrain));
				}
			}

			return best;
		}

		private static bool IsSite(GameView view, int x, int y, List<(int X, int Y)> cities) =>
			y >= 3 && y < 47 && view.CitySiteScore(x, y) >= 8 && cities.All(c => view.Distance(x, y, c.X, c.Y) >= CityDistance);

		#endregion

		#region Cities

		private static bool IsDefender(GameView view, UnitTypeEnum type) =>
			view.Definition(type).UnitRoleType == UnitStrategyTypeEnum.Defense;

		private static int WantedDefenders(GameView view, CityInfo city) => (city.Size >= 6 || view.Turn > 200 ? 2 : 1) + (view.Turn > 60 ? 1 : 0);

		private bool StaysHome(GameView view, UnitInfo unit)
		{
			foreach (CityInfo city in view.MyCities)
			{
				if (city.X == unit.X && city.Y == unit.Y)
				{
					// the units with the lowest numbers are the ones that stay
					int before = view.MyUnits.Count(u => u.X == city.X && u.Y == city.Y && u.ID < unit.ID && IsDefender(view, u.Type));

					return city.HomeDefenders + before < WantedDefenders(view, city);
				}
			}

			return false;
		}

		public override int ChooseProduction(GameView view, int cityID, int[] options)
		{
			CityInfo city = view.MyCity(cityID);
			int defenders = city.HomeDefenders + view.MyUnits.Count(u => u.X == city.X && u.Y == city.Y && IsDefender(view, u.Type));
			int defender = BestDefender(view, options);

			if (defender >= 0 && defenders == 0)
				return defender;

			int settlers = view.MyUnits.Count(u => u.Type == UnitTypeEnum.Settler) +
				view.MyCities.Count(c => c.ID != cityID && c.Production == (int)UnitTypeEnum.Settler);

			if (this.sitesLeft && city.Size >= 2 && settlers < Math.Max(2, view.MyCities.Count() / 2) && options.Contains((int)UnitTypeEnum.Settler))
				return (int)UnitTypeEnum.Settler;

			if (defender >= 0 && defenders < WantedDefenders(view, city))
				return defender;

			foreach (int improvement in Wanted(city))
			{
				if (options.Contains(-improvement))
					return -improvement;
			}

			return Classic;
		}

		private static IEnumerable<int> Wanted(CityInfo city)
		{
			if (city.Size >= 3 || city.InDisorder) yield return Temple;
			if (city.Size >= 4) yield return CityWalls;
			if (city.Size >= 3) yield return Library;
			if (city.Size >= 4) yield return MarketPlace;
			if (city.Size >= 6 || city.InDisorder) yield return Colosseum;
			if (city.Size >= 8) yield return Aqueduct;
			if (city.Size >= 5) yield return University;
			if (city.Size >= 6) yield return Bank;
			if (city.Size >= 8 || city.InDisorder) yield return Cathedral;
			if (city.Size >= 7) yield return Factory;
		}

		private static int BestDefender(GameView view, int[] options)
		{
			int best = -1;

			foreach (int option in options)
			{
				if (option >= 0 && option < 28 && IsDefender(view, (UnitTypeEnum)option) &&
					(best < 0 || view.Definition((UnitTypeEnum)option).DefenseStrength > view.Definition((UnitTypeEnum)best).DefenseStrength))
				{
					best = option;
				}
			}

			return best;
		}

		#endregion

		public override int ChooseTechnology(GameView view, int[] options)
		{
			foreach (TechnologyAdvanceEnum goal in ResearchPlan)
			{
				int step = StepTowards(view, goal, options);

				if (step >= 0)
					return step;
			}

			return Classic;
		}

		/// <summary>The first technology on the way to the goal that can be learned now, or -1.</summary>
		private static int StepTowards(GameView view, TechnologyAdvanceEnum goal, int[] options)
		{
			if (goal == TechnologyAdvanceEnum.None || view.HasTechnology(goal))
				return -1;

			if (options.Contains((int)goal))
				return (int)goal;

			(TechnologyAdvanceEnum first, TechnologyAdvanceEnum second) = view.Requirements(goal);
			int step = StepTowards(view, first, options);

			return step >= 0 ? step : StepTowards(view, second, options);
		}
	}
}
