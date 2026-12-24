using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenCiv1.Bots.Protocol
{
	/// <summary>
	/// A bot for the human player's seat. It fills the land it can reach with cities, keeps them guarded and content, grows
	/// their science and trade, and wins with a spaceship. It knows the game only through the protocol, and the rules by their names
	/// in Hello.
	/// </summary>
	public class Strategist : ISeatBot
	{
		private const int Despotism = 1, Monarchy = 2, Republic = 4, Democracy = 5;

		private static readonly string[] ResearchPlan =
		[
			"Alphabet", "Code of Laws", "Writing", "Literacy", "The Republic", "Bronze Working", "Currency", "Trade", "Ceremonial Burial",
			"Masonry", "Philosophy", "Banking", "Astronomy", "University", "Construction", "Medicine", "Invention", "Gunpowder",
			"Theory of Gravity", "Sanitation", "Railroad", "Industrialization", "The Corporation", "Electricity", "Refining",
			"Electronics", "Explosives", "Conscription", "Steel", "Automobile", "Computers", "Space Flight", "Plastics", "Robotics", "Superconductor"
		];

		private Hello hello = new();
		private World world = null!;
		private IGameLink game = null!;
		private Turn turn = new();
		private readonly Dictionary<string, int> advances = new(), improvements = new();
		private HashSet<int> known = new();

		// where each settler is going, by unit; the worker settlers; and units on other errands
		private readonly Dictionary<int, int> sites = new();
		private readonly Dictionary<int, int> jobs = new();
		private readonly Dictionary<int, int> guards = new();
		private int[] use = [];
		private int[] danger = [];
		private bool sitesLeft = true;
		private bool revolution = false;

		public string Name => "strategist";

		/// <summary>What the bot did and why, for the arena's logs</summary>
		public Action<string>? Log { get; set; }

		public string? Reason { get; private set; }

		#region Rules by name

		private static string Key(string name) => new(name.Where(char.IsLetter).Select(char.ToLowerInvariant).ToArray());

		private void Start(IGameLink link)
		{
			this.game = link;
			this.hello = link.Hello;
			this.world = new World(this.hello);

			foreach (Advance advance in this.hello.Advances)
				this.advances.TryAdd(Key(advance.Name), advance.Id);

			foreach (Improvement improvement in this.hello.Improvements)
				this.improvements.TryAdd(Key(improvement.Name), improvement.Id);
		}

		private bool Knows(string advance) => this.advances.TryGetValue(Key(advance), out int id) && this.known.Contains(id);

		private int ImprovementID(string name) => this.improvements.GetValueOrDefault(Key(name), -1);

		private UnitType TypeOf(UnitState unit) => this.hello.UnitTypes[unit.Type];

		private bool IsGuard(UnitState unit) => TypeOf(unit) is { Domain: 0, Role: 1 };

		private int Place(UnitState unit) => this.world.At(unit.X, unit.Y);

		private int Place(CityState city) => this.world.At(city.X, city.Y);

		#endregion

		public void PlayTurn(IGameLink link, Turn now)
		{
			if (this.world == null)
				Start(link);

			this.game = link;
			Update(now);
			Government();

			foreach (UnitState unit in this.turn.Units.Where(u => TypeOf(u).Role == 5).ToArray())
				MoveSettlers(unit);

			foreach (UnitState unit in this.turn.Units.Where(u => TypeOf(u).Role != 5).ToArray())
				MoveArmy(unit);

			Update(this.game.State());

			foreach (CityState city in this.turn.Cities.ToArray())
				Content(city);

			foreach (CityState city in this.turn.Cities.OrderByDescending(c => c.Shields).ToArray())
				Produce(city);

			Rates();
			Buy();
			Spaceship();
		}

		private void Update(Turn now)
		{
			this.turn = now;
			this.known = now.Civ.Advances.ToHashSet();
			this.world.Learn(now.Squares);
			this.world.FindRegions();

			this.use = new int[this.world.Count];

			foreach (int city in now.Cities.Select(Place).Concat(now.SeenCities.Select(c => this.world.At(c.X, c.Y))))
				foreach (int square in this.world.CitySquares[city])
					if (square >= 0)
						this.use[square]++;

			LookForDanger(now.SeenUnits);
			this.bestDefense = now.Cities.SelectMany(c => c.CanBuild.Units).Select(u => this.hello.UnitTypes[u]).Where(t => t is { Domain: 0, Role: 1 })
				.Select(t => t.Defense).DefaultIfEmpty(1).Max();

			HashSet<int> alive = now.Units.Select(u => u.Id).ToHashSet();

			foreach (var tasks in new[] { this.sites, this.jobs, this.guards })
				foreach (int gone in tasks.Keys.Where(id => !alive.Contains(id)).ToArray())
					tasks.Remove(gone);
		}

		/// <summary>The attack strength that can reach each square soon.</summary>
		private void LookForDanger(List<SeenUnit> units)
		{
			this.turn.SeenUnits = units;
			this.danger = new int[this.world.Count];

			foreach (SeenUnit unit in units)
			{
				UnitType type = this.hello.UnitTypes[unit.Type];

				if (type.Attack == 0 || AtPeace(unit.Owner))
					continue;

				foreach ((int at, int _) in this.world.Around(this.world.At(unit.X, unit.Y), Math.Min(type.Move / 3, 3) + 1))
					this.danger[at] += type.Attack;
			}
		}

		private bool AtPeace(int civ) => this.turn.Others.Find(o => o.Civ == civ)?.Peace ?? false;

		#region Orders

		private Result Do(BotAction action)
		{
			Result result = this.game.Act(action);

			if (result.Civ != null)
				this.turn.Civ = result.Civ;

			this.world.Learn(result.Squares);

			if (result.SeenUnits != null)
				LookForDanger(result.SeenUnits);

			if (action.Unit >= 0)
			{
				int i = this.turn.Units.FindIndex(u => u.Index == action.Unit);

				if (i >= 0 && result.Unit == null)
					this.turn.Units.RemoveAt(i);
				else if (i >= 0)
					this.turn.Units[i] = result.Unit!;
			}

			if (result.City != null)
			{
				int i = this.turn.Cities.FindIndex(c => c.Index == result.City.Index);

				if (i >= 0)
					this.turn.Cities[i] = result.City;
			}

			return result;
		}

		private Result Order(UnitState unit, string action, int to = -1) =>
			Do(new BotAction { Action = action, Unit = unit.Index, To = to < 0 ? null : this.world.Place(to) });

		private UnitState? Find(int index) => this.turn.Units.Find(u => u.Index == index);

		private int travelGoal = -1, travelStep = -1;

		/// <summary>Walks towards a square until the moves are spent.</summary>
		private void Travel(UnitState unit, int to, bool careful)
		{
			int index = unit.Index;

			for (int i = 0; i < 12 && Find(index) is UnitState at && at.MovesLeft > 0 && Place(at) != to; i++)
			{
				var ways = this.world.Walk(Place(at), 400, s => s != to && Blocked(s, careful));

				if (!ways.ContainsKey(to))
					return;

				this.travelGoal = to;
				this.travelStep = World.FirstStep(ways, Place(at), to);

				if (!Order(at, "move", this.travelStep).Ok)
					return;
			}
		}

		private bool Blocked(int at, bool careful) => (careful && this.danger[at] > 0 && !IsOwnCity(at)) || IsForeign(at);

		private bool IsOwnCity(int at) => this.turn.Cities.Exists(c => Place(c) == at);

		private bool IsForeign(int at) => this.turn.SeenUnits.Exists(u => this.world.At(u.X, u.Y) == at) ||
			this.turn.SeenCities.Exists(c => this.world.At(c.X, c.Y) == at);

		#endregion

		#region Settlers

		private void MoveSettlers(UnitState unit)
		{
			int index = unit.Index;

			if (unit.Orders is >= 4 and <= 10)
				return;

			if (this.turn.Cities.Count == 0 && this.turn.Number > 0 && this.world.SiteValue(Place(unit), this.use) > 0 && Order(unit, "found_city").Ok)
				return;

			for (int i = 0; i < 6 && Find(index) is UnitState settler && settler.MovesLeft > 0; i++)
			{
				int at = Place(settler);
				var ways = this.world.Walk(at, 60, s => Blocked(s, true));
				int site = this.jobs.ContainsKey(settler.Id) ? -1 : BestSite(settler, ways);

				if (site >= 0)
				{
					this.sites[settler.Id] = site;

					if (site == at)
					{
						if (Order(settler, "found_city").Ok)
							return;

						this.badSites.Add(site);
						continue;
					}

					if (!Order(settler, "move", World.FirstStep(ways, at, site)).Ok)
						break;

					continue;
				}

				this.sites.Remove(settler.Id);
				(int square, string work) = BestJob(settler, ways);

				if (square < 0)
				{
					// nothing to do: home, or into a new city's site when one turns up
					this.jobs.Remove(settler.Id);
					break;
				}

				this.jobs[settler.Id] = square;

				if (square == at)
				{
					if (!Order(settler, work).Ok)
						this.badJobs.Add((square, work));
				}
				else if (!Order(settler, "move", World.FirstStep(ways, at, square)).Ok)
				{
					break;
				}
			}

			// a worker is free again when its work is done
			if (Find(index) is UnitState left && left.Orders is < 4 or > 10)
				this.jobs.Remove(left.Id);
		}

		private readonly HashSet<int> badSites = new();
		private readonly HashSet<(int, string)> badJobs = new();

		private int BestSite(UnitState? unit, Dictionary<int, (int Cost, int From)> ways)
		{
			int best = -1;
			double bestValue = 0;
			int[] taken = this.sites.Where(s => s.Key != unit?.Id).Select(s => s.Value).ToArray();
			HashSet<int> close = new();

			foreach (int city in this.turn.Cities.Select(Place).Concat(this.turn.SeenCities.Select(c => this.world.At(c.X, c.Y))).Concat(taken))
				foreach ((int square, int _) in this.world.Around(city, CitySpace - 1))
					close.Add(square);

			foreach ((int at, (int cost, int _)) in ways)
			{
				if (close.Contains(at) || this.badSites.Contains(at) || this.world.Place(at)[1] is < 2 or > 47)
					continue;

				double value = this.world.SiteValue(at, this.use);

				if (value < 30)
					continue;

				value -= cost * (this.turn.Cities.Count == 0 ? 3.0 : 0.8);

				if (value > bestValue || best < 0)
					(best, bestValue) = (at, value);
			}

			return best;
		}

		private int CitySpace => 3;

		/// <summary>The best work on the land of the cities within reach.</summary>
		private (int At, string Work) BestJob(UnitState settler, Dictionary<int, (int Cost, int From)> ways)
		{
			(int At, string Work) best = (-1, "");
			double bestValue = 0;
			bool despotism = this.turn.Civ.Government <= Despotism;
			HashSet<int> taken = this.turn.Units.Where(u => u.Id != settler.Id && TypeOf(u).Role == 5 && u.Orders is >= 4 and <= 10).Select(Place).ToHashSet();

			foreach (int other in this.jobs.Where(j => j.Key != settler.Id).Select(j => j.Value))
				taken.Add(other);

			foreach (CityState city in this.turn.Cities)
			{
				int[] squares = this.world.CitySquares[Place(city)];

				for (int i = 0; i < squares.Length; i++)
				{
					int at = squares[i];

					if (at < 0 || !this.world.IsLand(at) || taken.Contains(at) || !ways.TryGetValue(at, out var way) || at == Place(city))
						continue;

					double worked = (city.Worked & (1u << i)) != 0 ? 1.0 : 0.35;

					foreach ((string work, double value, int turns) in Works(at, despotism))
					{
						double worth = value * worked / (turns + way.Cost / 3.0 + 1);

						if (worth > bestValue && !this.badJobs.Contains((at, work)))
							(best, bestValue) = ((at, work), worth);
					}
				}
			}

			return best;
		}

		private IEnumerable<(string Work, double Value, int Turns)> Works(int at, bool despotism)
		{
			int terrain = this.world.Terrain[at];
			bool road = this.world.Has(at, SquareFlags.Road);

			if (this.world.Has(at, SquareFlags.City))
				yield break;

			if (this.world.Has(at, SquareFlags.Pollution))
				yield return ("pollution", 30, 4);

			if (!road && (terrain != 11 || Knows("Bridge Building")))
			{
				double value = terrain is 0 or 1 or 2 ? 4 : 0.7;
				yield return ("road", value, 2 * this.hello.Terrain[Math.Min(terrain, 11)].MoveCost);
			}
			else if (road && !this.world.Has(at, SquareFlags.Railroad) && Knows("Railroad"))
			{
				yield return ("road", 3, 4 * this.hello.Terrain[Math.Min(terrain, 11)].MoveCost);
			}

			bool improved = this.world.Has(at, SquareFlags.Irrigation) || this.world.Has(at, SquareFlags.Mine);

			if (improved)
				yield break;

			if (terrain is 0 or 1 or 2 or 11 && HasWater(at) && (!despotism || terrain is 0 or 1))
				yield return ("irrigation", 4.5, 5);

			if (terrain == 4)
				yield return ("mine", 16, 10);
			else if (terrain is 8 or 9)
				yield return ("mine", 12, 15);
			else if (terrain == 5 || (terrain == 0 && !HasWater(at)))
				yield return ("mine", 1.5, 8);
		}

		private bool HasWater(int at) => this.world.RiverHere[at] || this.world.Near[at].Any(n => Beside(at, n) &&
			(this.world.Terrain[n] is World.Ocean or 11 || this.world.Has(n, SquareFlags.Irrigation)));

		/// <summary>On the square map water does not flow over corners.</summary>
		private bool Beside(int from, int to)
		{
			int[] a = this.world.Place(from), b = this.world.Place(to);

			return this.hello.Directions.Any(d => d[1] == 1 && d[0] == 1 && this.hello.Directions.Any(e => e[0] == 2)) || a[0] == b[0] || a[1] == b[1];
		}

		#endregion

		#region Army

		private int Garrison(int at) => this.turn.Units.Count(u => IsGuard(u) && !IsOld(u) && Place(u) == at);

		private int bestDefense = 1;

		/// <summary>Of a kind far behind the best the civilization can build</summary>
		private bool IsOld(UnitState unit) => TypeOf(unit).Defense * 2 < this.bestDefense;

		private int WantedGuards(CityState city)
		{
			int at = Place(city);
			int wanted = this.turn.Number > 110 && (IsBorder(city) || HasImprovement(city, "Palace")) ? 2 : 1;

			if (this.danger[at] > 0)
				wanted++;

			if (this.danger[at] >= 6)
				wanted++;

			return Math.Min(wanted, 4) + (this.turn.Civ.Spaceship.Launched && HasImprovement(city, "Palace") ? 3 : 0);
		}

		private readonly Dictionary<int, (int Turn, bool Border)> borders = new();

		/// <summary>Another civilization's city or land is within a few days' march</summary>
		private bool IsBorder(CityState city)
		{
			if (!this.borders.TryGetValue(city.Index, out var known) || this.turn.Number - known.Turn > 9)
			{
				int at = Place(city);
				HashSet<int> foreign = this.turn.SeenCities.Where(c => c.Owner != 0).Select(c => this.world.At(c.X, c.Y)).ToHashSet();
				known = (this.turn.Number, this.world.Around(at, 7).Any(s => foreign.Contains(s.At) && this.world.Region[s.At] == this.world.Region[at]));
				this.borders[city.Index] = known;
			}

			return known.Border;
		}

		private void MoveArmy(UnitState unit)
		{
			UnitType type = TypeOf(unit);

			if (type.Domain != 0)
			{
				Order(unit, "sentry");
				return;
			}

			int at = Place(unit);
			CityState? here = this.turn.Cities.Find(c => Place(c) == at);

			if (type.Role == 7)
			{
				MoveCaravan(unit);
				return;
			}

			// a unit of another age only costs shields once better ones stand here
			if (here != null && IsGuard(unit) && IsOld(unit) && Garrison(at) >= WantedGuards(here) && this.turn.Civ.Government > Despotism)
			{
				Order(unit, "disband");
				return;
			}

			if (IsGuard(unit))
			{
				if (here != null)
				{
					// the first ones stay
					int before = this.turn.Units.TakeWhile(u => u.Id != unit.Id).Count(u => IsGuard(u) && Place(u) == at);

					if (before < WantedGuards(here))
					{
						this.guards[unit.Id] = at;

						if (unit.Orders is not (1 or 2))
							Order(unit, "fortify");

						return;
					}
				}

				// a city that lacks a guard
				var ways = this.world.Walk(at, 60, s => Blocked(s, false));
				CityState? need = this.turn.Cities
					.Where(c => ways.ContainsKey(Place(c)) && Garrison(Place(c)) + this.guards.Count(g => g.Value == Place(c) && g.Key != unit.Id &&
						Find(g.Key) is UnitState u && Place(u) != g.Value) < WantedGuards(c))
					.OrderBy(c => ways[Place(c)].Cost + 20 * Garrison(Place(c))).FirstOrDefault();

				if (need != null)
				{
					this.guards[unit.Id] = Place(need);
					Travel(unit, Place(need), false);
					return;
				}

				this.guards.Remove(unit.Id);
			}

			if (Attack(unit))
				return;

			if (this.turn.Units.Count(u => TypeOf(u) is { Domain: 0, Role: 0 or 1 or 6 } && this.explorers.Contains(u.Id)) < 2 || this.explorers.Contains(unit.Id))
			{
				if (Explore(unit))
				{
					this.explorers.Add(unit.Id);
					return;
				}

				this.explorers.Remove(unit.Id);
			}

			if (here != null)
			{
				if (unit.Orders is not (1 or 2) && !Order(unit, "fortify").Ok)
					Order(unit, "sentry");
			}
			else if (this.turn.Cities.Count > 0)
			{
				var ways = this.world.Walk(at, 90, s => Blocked(s, false));
				CityState? home = this.turn.Cities.Where(c => ways.ContainsKey(Place(c))).MinBy(c => ways[Place(c)].Cost);

				if (home != null)
					Travel(unit, Place(home), false);
			}
		}

		private readonly HashSet<int> explorers = new();

		/// <summary>Attacks a unit next to it that threatens and will probably lose.</summary>
		private bool Attack(UnitState unit)
		{
			UnitType type = TypeOf(unit);

			if (type.Attack == 0 || unit.MovesLeft < 3)
				return false;

			foreach (int next in this.world.Near[Place(unit)])
			{
				SeenUnit[] enemies = this.turn.SeenUnits.Where(u => this.world.At(u.X, u.Y) == next && !AtPeace(u.Owner)).ToArray();

				if (enemies.Length == 0 || !this.world.IsLand(next) || this.turn.SeenCities.Exists(c => this.world.At(c.X, c.Y) == next))
					continue;

				double defense = enemies.Max(e => this.hello.UnitTypes[e.Type].Defense) * this.hello.Terrain[Math.Min(this.world.Terrain[next], 11)].Defense / 2.0;

				if (type.Attack * (unit.Veteran ? 1.5 : 1) > defense * 1.2)
				{
					Order(unit, "move", next);
					return true;
				}
			}

			return false;
		}

		/// <summary>Goes to the nearest hut or edge of the known land.</summary>
		private bool Explore(UnitState unit)
		{
			int index = unit.Index;

			for (int i = 0; i < 9 && Find(index) is UnitState scout && scout.MovesLeft > 0; i++)
			{
				int at = Place(scout);
				var ways = this.world.Walk(at, 75, s => Blocked(s, true));
				int goal = -1, bestCost = int.MaxValue;

				foreach ((int square, (int cost, int _)) in ways)
				{
					if (square == at)
						continue;

					int price = this.world.Hut[square] ? cost - 12 : this.world.Near[square].Any(n => this.world.Terrain[n] < 0) ? cost : int.MaxValue;

					if (price < bestCost)
						(goal, bestCost) = (square, price);
				}

				if (goal < 0)
					return i > 0;

				if (!Order(scout, "move", World.FirstStep(ways, at, goal)).Ok)
					return i > 0;
			}

			return true;
		}

		// the cities each city's caravans went to
		private readonly HashSet<(int Home, int To)> routes = new();

		private void MoveCaravan(UnitState unit)
		{
			int goal = CaravanGoal(unit.HomeCity, Place(unit));

			if (goal < 0)
				return;

			this.routes.RemoveWhere(r => r.Home == unit.HomeCity && r.To == goal);
			Travel(unit, goal, true);

			if (Find(unit.Index) == null)
				this.routes.Add((unit.HomeCity, goal));
		}

		/// <summary>The city whose trade route with a city is worth most, or the wonder being built.</summary>
		private int CaravanGoal(int home, int from)
		{
			CityState? wonder = this.turn.Cities.Find(c => c.Index == this.wonderCity && c.Building.Improvement is int id &&
				this.hello.Improvements.First(i => i.Id == id) is { Wonder: true } w && c.ShieldBox < w.Cost);
			CityState? origin = this.turn.Cities.Find(c => c.Index == home);

			if (origin == null)
				return wonder == null ? -1 : Place(wonder);

			var ways = this.world.Walk(from, 240, s => Blocked(s, false) && !this.turn.SeenCities.Exists(c => this.world.At(c.X, c.Y) == s));
			Dictionary<int, int> steps = this.world.Around(Place(origin), 40).ToDictionary(a => a.At, a => a.Steps);
			int best = -1;
			double bestValue = 0;

			if (this.routes.Count(r => r.Home == home) < 3)
			{
				foreach ((int at, int trade, bool own) in this.turn.Cities.Select(c => (Place(c), c.Trade, true))
					.Concat(this.turn.SeenCities.Where(c => AtPeace(c.Owner)).Select(c => (this.world.At(c.X, c.Y), c.Size * 2, false))))
				{
					if (this.routes.Contains((home, at)) || !steps.TryGetValue(at, out int distance) || (own && distance < 10) || !ways.TryGetValue(at, out var way))
						continue;

					double value = (trade + origin.Trade) * (own ? 1.0 / 16 : 1.0 / 8) * 30 + (distance + 10) * (trade + origin.Trade) / (own ? 48.0 : 24.0) - way.Cost / 6.0;

					if (value > bestValue)
						(best, bestValue) = (at, value);
				}
			}

			if (wonder != null && (bestValue < 60 || Builds(wonder, "Apollo Program")) && wonder.Index != home && ways.ContainsKey(Place(wonder)))
				return Place(wonder);

			return best;
		}

		#endregion

		#region Cities

		private int wonderCity = -1;

		private bool HasImprovement(CityState city, string name) => city.Improvements.Contains(ImprovementID(name));

		/// <summary>Puts the citizens to work, with as many entertainers as keep the city content.</summary>
		private void Content(CityState city)
		{
			int working = System.Numerics.BitOperations.PopCount(city.Worked & 0xfffff);
			bool wrong = city.Unhappy + Growing(city) > city.Happy || city.Specialists > 0 || city.Food < 0 || working != city.Size;

			if (!wrong && (this.turn.Number + city.Index) % 4 != 0)
				return;

			for (int entertainers = Math.Max(0, city.Specialists - 1); entertainers <= city.Size; entertainers++)
			{
				Result result = Do(new BotAction { Action = "arrange", City = city.Index, Index = entertainers, Squares = BestSquares(city, city.Size - entertainers) });

				if (result.City == null)
					return;

				city = result.City;

				if (city.Unhappy + Growing(city) <= city.Happy)
					return;
			}
		}

		/// <summary>The squares that give a city the most, with food enough for it to grow while it is small.</summary>
		private uint? BestSquares(CityState city, int citizens)
		{
			if (city.Yields is not int[]?[] yields)
				return null;

			int eaten = Enumerable.Range(0, 21).Where(i => (city.Worked & (1u << i)) != 0 && yields[i] != null).Sum(i => yields[i]![0]) - city.Food;
			int surplus = city.Size < 3 ? 2 : city.Size < 8 && this.turn.Civ.Government > Monarchy ? 3 : city.Size < 6 ? 1 : city.Unhappy > 0 || (city.Size >= 10 && !HasImprovement(city, "Aqueduct")) ? 0 : 1;
			// (shields are scarcest: they count for more while a city has few)
			double shield = city.Shields < 2 + city.Size * 0.6 ? 2.8 : 2.0, trade = this.turn.Number < 60 ? 0.8 : 1.3;
			uint best = 0;
			int most = int.MinValue;

			for (double food = 0.6; food < 6; food += 0.4)
			{
				int[] chosen = Enumerable.Range(0, 20).Where(i => yields[i] != null)
					.OrderByDescending(i => yields[i]![0] * food + yields[i]![1] * shield + yields[i]![2] * trade).Take(citizens).ToArray();
				int left = chosen.Sum(i => yields[i]![0]) + (yields[20]?[0] ?? 0) - eaten;

				// (more food weight only where it brings more food)
				if (left <= most)
					continue;

				(best, most) = (chosen.Aggregate(0u, (mask, i) => mask | (1u << i)), left);

				if (left >= surplus)
					break;
			}

			return best;
		}

		/// <summary>1 when the city will have one more unhappy citizen after this turn</summary>
		private static int Growing(CityState city) => city.Unhappy > 0 && city.FoodBox + city.Food >= (city.Size + 1) * 10 ? 1 : 0;

		private bool Builds(CityState city, string improvement) => city.Building.Improvement == ImprovementID(improvement);

		private void Produce(CityState city)
		{
			(int? unit, int? improvement, string why) = Choose(city);

			if (unit == null && improvement == null)
				return;

			if (city.Building.UnitType != unit || city.Building.Improvement != improvement)
				Do(new BotAction { Action = "build", City = city.Index, UnitType = unit, Improvement = improvement });

			if (improvement is int wonder && this.hello.Improvements.FirstOrDefault(i => i.Id == wonder)?.Wonder == true)
				this.wonderCity = city.Index;

			Reason = why;
		}

		private (int? Unit, int? Improvement, string Why) Choose(CityState city)
		{
			int at = Place(city);
			int guards = Garrison(at);
			UnitType[] units = city.CanBuild.Units.Select(u => this.hello.UnitTypes[u]).ToArray();
			bool threatened = this.danger[at] > 0;

			// while nobody threatens, the cheapest will do
			UnitType? guard = units.Where(u => u is { Domain: 0, Role: 1 })
				.OrderByDescending(u => threatened || this.turn.Number > 70 ? u.Defense * 100 - u.Cost : u.Defense * 5 - u.Cost).FirstOrDefault();
			UnitType? settlers = units.FirstOrDefault(u => u.Role == 5);
			if (guard != null && (guards == 0 || (threatened && guards < WantedGuards(city))))
				return (guard.Id, null, "guard");

			int settlersNow = this.turn.Units.Count(u => TypeOf(u).Role == 5);
			int settlersComing = this.turn.Cities.Count(c => c.Index != city.Index && c.Building.UnitType is int t && this.hello.UnitTypes[t].Role == 5);

			// somebody must see the land before it can be settled
			UnitType? scout = units.Where(u => u is { Domain: 0, Attack: > 0 }).OrderBy(u => u.Cost - u.Move * 3).FirstOrDefault();

			if (scout != null && this.explorers.Count == 0 && !threatened && this.turn.Cities.All(c => c.Index == city.Index || c.Building.UnitType != scout.Id) &&
				this.turn.Units.Count(u => TypeOf(u).Role is 0 or 1) <= this.turn.Cities.Count && HasFrontier(city) && !this.turn.Civ.Spaceship.Exists)
			{
				return (scout.Id, null, "scout");
			}

			if (settlers != null && (city.Size >= 2 || city.Food > 0) && HasSite(city))
			{
				int travelling = this.sites.Count;

				if (travelling + settlersComing < Math.Max(3, this.turn.Cities.Count))
				{
					// a city of one citizen would be given up: its shields wait
					if (city.Size > 1 || city.ShieldBox + city.Shields < settlers.Cost)
						return (settlers.Id, null, "settlers");

					Improvement? wait = city.CanBuild.Improvements.Select(id => this.hello.Improvements.First(i => i.Id == id))
						.Where(i => i.Cost > city.ShieldBox + city.Shields).MaxBy(i => i.Cost);

					if (wait != null)
						return (null, wait.Id, "waiting");
				}
			}

			if (guard != null && guards < WantedGuards(city))
				return (guard.Id, null, "guard");

			if (settlers != null && city.Size >= 3 && settlersNow + settlersComing < Math.Max(1, (this.turn.Cities.Count + 1) / 2) && city.Food >= 1)
				return (settlers.Id, null, "workers");

			// everybody helps the Apollo Program
			if (units.FirstOrDefault(u => u.Role == 7) is UnitType helper && Knows("Space Flight") && city.Index != this.wonderCity && city.Shields >= 4 &&
				this.turn.Cities.Exists(c => c.Index == this.wonderCity && Builds(c, "Apollo Program") && c.ShieldBox + 50 *
					this.turn.Units.Count(u => TypeOf(u).Role == 7) < 600))
			{
				return (helper.Id, null, "caravan for the wonder");
			}

			// what pays back soonest, as far as the trade can keep it
			static string name(Improvement improvement) => Key(improvement.Name);
			int upkeep = Upkeep() + this.turn.Cities.Sum(c => c.Building.Improvement is int id ? this.hello.Improvements.First(i => i.Id == id).Upkeep : 0) -
				(city.Building.Improvement is int own ? this.hello.Improvements.First(i => i.Id == own).Upkeep : 0);
			double budget = this.turn.Cities.Sum(c => c.Trade) * (this.turn.Civ.Government <= Monarchy ? 0.25 : 0.4);
			int best = -1;
			double bestValue = 0.004;

			foreach (int id in city.CanBuild.Improvements)
			{
				Improvement improvement = this.hello.Improvements.First(i => i.Id == id);
				double worth = Worth(city, improvement);

				if (improvement.Upkeep > 0 && upkeep + improvement.Upkeep > budget && !threatened && name(improvement) != "marketplace")
					continue;

				int left = Math.Max(1, improvement.Cost - city.ShieldBox);
				double value = worth / (left + 15);

				// far too large for this city
				if (left > Math.Max(city.Shields, 1) * 50)
					value *= 0.2;

				if (value > bestValue)
					(best, bestValue) = (id, value);
			}

			if (best >= 0)
				return (null, best, "improvement");

			UnitType? caravan = units.FirstOrDefault(u => u.Role == 7);

			if (caravan != null && CaravanGoal(city.Index, at) >= 0 && this.turn.Units.Count(u => u.HomeCity == city.Index && TypeOf(u).Role == 7) < 1 && city.Shields >= 3)
				return (caravan.Id, null, "caravan");

			if (settlers != null && city.Size >= 3 && settlersNow + settlersComing < Math.Max(2, this.turn.Cities.Count * 2 / 3) && city.Food >= 2)
				return (settlers.Id, null, "more workers");

			// shields wait for something better
			Improvement? any = city.CanBuild.Improvements.Select(id => this.hello.Improvements.First(i => i.Id == id))
				.Where(i => i.Cost > city.ShieldBox + city.Shields).MaxBy(i => (i.Wonder ? 1000 : 0) + i.Cost);

			if (any != null)
				return (null, any.Id, "waiting");

			return guard != null && guards < 3 ? (guard.Id, null, "spare guard") : settlers != null && city.Size >= 3 ? (settlers.Id, null, "spare workers") :
				guard != null ? (guard.Id, null, "spare guard") : (null, null, "");
		}

		private bool HasFrontier(CityState city) =>
			this.world.Walk(Place(city), 60, s => Blocked(s, true)).Keys.Any(at => this.world.Near[at].Any(n => this.world.Terrain[n] < 0));

		private bool HasSite(CityState city) => BestSite(null, this.world.Walk(Place(city), 45, s => Blocked(s, true))) >= 0;

		private double Worth(CityState city, Improvement improvement)
		{
			string name = Key(improvement.Name);
			// (the rates change: about two thirds go to science, and gold buys as well)
			double trade = city.Trade, science = 0.65, money = 0.35;
			bool unhappy = city.Specialists > 0 || city.Unhappy >= city.Happy + (city.Unhappy > 0 ? 0 : 1);
			double citizen = 3.5;
			bool threatened = this.danger[Place(city)] > 0;

			if (improvement.Wonder)
				return WonderWorth(city, name);

			double worth = name switch
			{
				"temple" => unhappy ? citizen * 1.5 : 0.5 + city.Size * 0.3,
				"library" => trade * science * 0.5,
				"marketplace" => trade * money * 0.5 + (city.Specialists > 0 ? 1 : 0),
				"university" => trade * science * 0.5,
				"bank" => trade * money * 0.5,
				"granary" => city.Size < 8 && city.Food >= 2 ? 1.8 : 0,
				"aqueduct" => city.Size >= 10 && city.Food > 0 ? 12 : 0,
				"courthouse" => 0,
				"citywalls" => threatened ? 14 : 0,
				"colosseum" => unhappy && city.Size >= 5 ? citizen * 3 : 0,
				"cathedral" => unhappy && city.Size >= 5 ? citizen * 3.5 : 0,
				"factory" => city.Shields * 0.5 * 1.6,
				"mfgplant" => city.Shields > 20 ? city.Shields * 0.3 * 1.6 : 0,
				"powerplant" or "hydroplant" or "nuclearplant" => HasImprovement(city, "Factory") && !HasImprovement(city, "Hydro Plant") &&
					!HasImprovement(city, "Power Plant") && !HasImprovement(city, "Nuclear Plant") ? city.Shields * 0.3 * 1.6 : 0,
				"masstransit" or "recyclingcntr" or "recyclingcenter" => city.Shields > 25 ? 5 : 0,
				"ssstructural" or "sscomponent" or "ssmodule" => ShipPartWorth(city, name),
				_ => 0
			};

			return Math.Max(0, worth - improvement.Upkeep);
		}

		private double WonderWorth(CityState city, string name)
		{
			int cities = this.turn.Cities.Count;
			bool best = this.turn.Cities.All(c => c.Shields <= city.Shields);

			if (name == "apolloprogram")
				return best || city.Index == this.wonderCity ? 5000 : 0;

			// one wonder at a time, in the strongest city
			if (!best || cities < 5)
				return 0;

			return name switch
			{
				"michelangeloschapel" => 20 + cities,
				"hanginggardens" => 8 + cities * 1.2,
				"jsbachscathedral" => 10 + cities * 1.5,
				"cureforcancer" => 10 + cities,
				"greatlibrary" => 10,
				"copernicusobservatory" or "isaacnewtonscollege" => 5 + city.Trade * 0.6,
				"darwinsvoyage" => 40,
				"setiprogram" => 60,
				"womenssuffrage" => 15,
				"shakespearestheatre" => city.Unhappy * 2,
				"pyramids" => 3,
				"greatwall" => 12,
				"hooverdam" => 20,
				"colossus" => city.Trade * 0.5,
				_ => 1
			};
		}

		// enough for a ship that flies well
		private static readonly int[] ShipPlan = [16, 2, 2, 1, 1, 1];

		private double ShipPartWorth(CityState city, string name)
		{
			int[] parts = this.turn.Civ.Spaceship.Parts;

			if (this.turn.Civ.Spaceship.Launched || parts.Length < 6)
				return 0;

			int building(string part) => this.turn.Cities.Count(c => c.Building.Improvement == ImprovementID(part));

			return name switch
			{
				"ssstructural" => city.Shields < 4 ? 0 : parts[0] + building("SS Structural") <= ShipPlan[0] ? 300 : 0,
				"sscomponent" => city.Shields < 6 ? 0 : parts[1] + parts[2] + building("SS Component") <= ShipPlan[1] + ShipPlan[2] ? 1100 : 0,
				_ => city.Shields < 8 ? 0 : parts[3] + parts[4] + parts[5] + building("SS Module") <= ShipPlan[3] + ShipPlan[4] + ShipPlan[5] ? 3000 : 0
			};
		}

		#endregion

		#region The civilization

		private void Government()
		{
			int now = this.turn.Civ.Government;

			if (now == 0 || this.turn.Cities.Count == 0)
				return;

			int wanted = Wanted();

			if (wanted != now && wanted > Despotism && !this.revolution)
			{
				Do(new BotAction { Action = "revolution" });
				this.revolution = true;
			}
			else if (wanted == now)
			{
				this.revolution = false;
			}
		}

		private int Wanted() => Knows("The Republic") ? Republic : Knows("Monarchy") ? Monarchy : Despotism;

		/// <summary>Everything a spaceship needs is known</summary>
		private bool ShipTime => Knows("Space Flight") && Knows("Plastics") && Knows("Robotics");

		private int Upkeep() => this.turn.Cities.Sum(c => c.Improvements.Sum(i => this.hello.Improvements.First(x => x.Id == i).Upkeep));

		/// <summary>As much science as the treasury allows, and luxuries when many cities need entertainers.</summary>
		private void Rates()
		{
			Civ civ = this.turn.Civ;

			if (this.turn.Cities.Count == 0)
				return;

			int upkeep = Upkeep();
			double trade = Math.Max(1, this.turn.Cities.Sum(c => c.Trade * (1 + (HasImprovement(c, "MarketPlace") ? 0.5 : 0) + (HasImprovement(c, "Bank") ? 0.5 : 0)))) * 0.9;
			int reserve = 10 + upkeep * 2;
			double wantedIncome = upkeep + (civ.Gold < reserve ? this.turn.Cities.Count * 0.6 : 0) + (upkeep > 0 ? trade * 0.1 : 0);

			// all that is still needed can be bought
			if (ShipTime && !civ.Spaceship.Launched)
				wantedIncome = trade;

			int citizens = this.turn.Cities.Sum(c => c.Size), idle = this.turn.Cities.Sum(c => c.Specialists);
			int luxury = idle * 5 > citizens ? 2 : idle * 9 > citizens ? 1 : 0;
			int tax = Math.Clamp((int)Math.Ceiling(wantedIncome / trade * 10), 0, civ.MaxRate);

			if (civ.Gold < 20 && upkeep > 0)
				tax = Math.Min(civ.MaxRate, tax + 2);

			tax = Math.Min(tax, 10 - luxury);
			int science = Math.Min(civ.MaxRate, 10 - luxury - tax);

			if (tax != civ.Tax || science != civ.Science)
				Do(new BotAction { Action = "rates", Tax = tax, Science = science });
		}

		/// <summary>Spends the gold above the reserve on what is most urgent.</summary>
		private void Buy()
		{
			int reserve = Math.Min(Upkeep() * 2, 100);

			foreach (CityState city in this.turn.Cities.OrderBy(BuyRank).ToArray())
			{
				bool urgent = this.danger[Place(city)] > 0 && Garrison(Place(city)) < WantedGuards(city);
				int available = this.turn.Civ.Gold - (urgent ? 0 : reserve);
				int cost = city.Building.UnitType is int u ? this.hello.UnitTypes[u].Cost :
					this.hello.Improvements.First(i => i.Id == city.Building.Improvement).Cost;
				int left = cost - city.ShieldBox;

				if (city.Disorder || city.BuyCost <= 0 || city.BuyCost > available || left <= city.Shields || (city.ShieldBox == 0 && !urgent))
					continue;

				bool wonder = city.Building.Improvement is int id && this.hello.Improvements.First(i => i.Id == id).Wonder;

				if (urgent || !wonder || city.Building.Improvement == ImprovementID("Apollo Program"))
					Do(new BotAction { Action = "buy", City = city.Index });
			}
		}

		private double BuyRank(CityState city)
		{
			bool guard = city.Building.UnitType is int u && this.hello.UnitTypes[u].Role == 1;
			bool settlers = city.Building.UnitType is int s && this.hello.UnitTypes[s].Role == 5;

			bool ship = city.Building.Improvement is int part && (part == ImprovementID("Apollo Program") || part == ImprovementID("SS Structural") ||
				part == ImprovementID("SS Component") || part == ImprovementID("SS Module"));

			return (this.danger[Place(city)] > 0 && guard ? 0 : ship ? 50 : settlers ? 100 : guard ? 200 : 300) + city.BuyCost * 0.2;
		}

		private void Spaceship()
		{
			Spaceship ship = this.turn.Civ.Spaceship;

			if (!ship.Exists || ship.Launched || ship.Parts.Length < 6)
				return;

			bool complete = Enumerable.Range(1, 5).All(i => ship.Parts[i] >= ShipPlan[i]) && ship.Parts[0] >= ShipPlan[0];

			if (complete || (ship.Chance >= 80 && ship.Parts.Skip(1).All(p => p > 0)))
				Do(new BotAction { Action = "spaceship" });
		}

		#endregion

		#region Questions

		public int Answer(Question question)
		{
			switch (question.Ask)
			{
				case "audience": return question.WithRole("grant");
				case "peace": case "ceasefire_for_advance": case "peace_for_gold": case "exchange_advances": case "surrender":
					return question.WithRole("accept");
				case "tribute": return question.WithRole((question.Gold ?? 0) <= this.turn.Civ.Gold / 2 ? "pay" : "refuse");
				case "demand_advance": return question.WithRole("give");
				case "cancel_treaty": return question.WithRole("refuse");
				case "war_for_gold": return question.WithRole("refuse");
				case "break_peace": case "weak_attack": return question.WithRole("cancel");
				case "diplomacy_menu": return question.WithRole("farewell");
				case "revolution": return question.WithRole("yes");
				case "launch": return question.WithRole("launch");
				case "caravan":
					// (the city on the way is not the goal)
					return this.travelGoal != this.travelStep ? question.WithRole("keep_moving") :
						question.Options.Exists(o => o.Role == "help_wonder" && !o.Disabled) ? question.WithRole("help_wonder") : question.WithRole("trade_route");
				case "government":
				{
					int wanted = Wanted();
					return question.Options.Find(o => o.Government == wanted)?.Id ?? question.Options[^1].Id;
				}
				case "research": case "take_advance": return ChooseAdvance(question);
				case "spaceship_component":
				{
					int[] parts = this.turn.Civ.Spaceship.Parts;
					return question.WithRole(parts.Length > 2 && parts[1] > parts[2] ? "fuel" : "propulsion");
				}
				case "spaceship_module":
				{
					int[] parts = this.turn.Civ.Spaceship.Parts;
					int least = parts.Length > 5 ? Enumerable.Range(3, 3).MinBy(i => parts[i]) : 3;
					return question.WithRole(least switch { 3 => "habitation", 4 => "life_support", _ => "solar" });
				}
				default: return question.Default;
			}
		}

		private int ChooseAdvance(Question question)
		{
			foreach (string goal in ResearchPlan)
			{
				if (this.advances.TryGetValue(Key(goal), out int id) && Step(id, question.Options) is Option option)
					return option.Id;
			}

			return question.Default;
		}

		/// <summary>The option that leads to an advance.</summary>
		private Option? Step(int advance, List<Option> options)
		{
			if (advance < 0 || this.known.Contains(advance))
				return null;

			if (options.Find(o => o.Advance == advance && !o.Disabled) is Option option)
				return option;

			foreach (int needed in this.hello.Advances.First(a => a.Id == advance).Requires)
			{
				if (Step(needed, options) is Option step)
					return step;
			}

			return null;
		}

		#endregion
	}
}
