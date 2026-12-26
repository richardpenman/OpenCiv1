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
	public partial class Strategist : ISeatBot
	{
		private const int Despotism = 1, Monarchy = 2, Republic = 4, Democracy = 5;

		private static readonly string[] ResearchPlan =
		[
			"Alphabet", "Map Making", "Code of Laws", "Writing", "Literacy", "The Republic", "Bronze Working", "Currency", "Trade", "Ceremonial Burial",
			"Masonry", "Astronomy", "Navigation", "Philosophy", "Banking", UseDemocracy ? "Democracy" : "Banking", "University", "Construction", "Medicine", "Invention", "Gunpowder",
			"Theory of Gravity", "Sanitation", "Railroad", "Industrialization", "The Corporation", "Electricity", "Refining",
			"Electronics", "Explosives", "Conscription", "Steel", "Automobile", "Computers", "Space Flight", "Plastics", "Robotics", "Superconductor"
		];

		// with neighbours to conquer
		private static readonly string[] WarPlan =
		[
			"Alphabet", "Bronze Working", "Masonry", "Mathematics", "Ceremonial Burial", "Gunpowder", "Metallurgy", "Conscription"
		];

		// every advance known makes the next one dearer: late in the game only those the spaceship needs
		private static readonly string[] ShipPlanAdvances = ["Banking", "University", "Gunpowder", "Railroad", "Industrialization", "Computers", "Space Flight", "Plastics", "Robotics"];
		private static readonly bool Direct = Environment.GetEnvironmentVariable("DIR") != "0";
		private static readonly int DirectFrom = int.Parse(Environment.GetEnvironmentVariable("DIF") ?? "28");

		// with ships early: there is land for many more cities overseas
		private static readonly string[] ColonyPlan =
		[
			"Alphabet", "Bronze Working", "Map Making", "Masonry", "Mathematics", "Ceremonial Burial", "Astronomy", "Navigation"
		];

		private static readonly bool Colonies = Environment.GetEnvironmentVariable("COL") != "0";

		// to conquer the world: ships that find the rivals, attackers better than their defenders, and no senate
		private static readonly string[] ConquestPlan =
		[
			"Alphabet", "Map Making", "Bronze Working", "Masonry", "Ceremonial Burial", "Code of Laws", "Monarchy", "Mathematics", "Currency", "Writing", "Astronomy",
			"Navigation", "Trade", "Gunpowder", "University", "Metallurgy", "Banking", "Magnetism", "Conscription"
		];

		private static readonly int ConquerUntil = int.Parse(Environment.GetEnvironmentVariable("CUN") ?? "300");

		private bool Conquering => Tactic == "C" && this.turn.Number < ConquerUntil && !ShipTime;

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
			Array.Clear(this.chosenParts);

			// (looked at again every ten turns, always at the same time, so that a log doesn't change the game)
			if (this.turn.Number % 10 == 0)
				this.borders.Clear();

			// (how much the rivals have to take is looked at now and then)
			if (this.turn.Number % 10 == 0 && this.turn.Cities.Count > 0)
			{
				int capital = Place(this.turn.Cities.Find(c => HasImprovement(c, "Palace")) ?? this.turn.Cities[0]);
				this.targets = Missions(capital).ToList();
				int unrobbed = this.targets.Count(t => t.Role == "steal");
				this.diplomatTime = this.turn.Number < 350 && !ShipTime && (unrobbed >= 3 || (this.diplomatTime && unrobbed > 0) || (Tactic == "M" && this.turn.Number < 90));
			}

			DropBurdens();
			Government();
			PlanFleet();
			PlanWar();

			foreach (UnitState unit in this.turn.Units.Where(u => TypeOf(u).Role == 5).ToArray())
				MoveSettlers(unit);

			foreach (UnitState unit in this.turn.Units.Where(u => TypeOf(u).Role != 5).ToArray())
			{
				// (a ship may have taken it along since: what is at sea doesn't walk back to the port)
				if (Find(unit.Index) is UnitState fresh && fresh.Id == unit.Id && !(IsSea(Place(fresh)) && TypeOf(fresh).Domain == 0))
					MoveArmy(fresh);
			}

			Update(this.game.State());

			PlanFestival();
			Rates();

			foreach (CityState city in this.turn.Cities.ToArray())
				Content(city);

			PlanCapital();
			PlanGreatWork();
			PlanShip();
			SellForShip();

			if (this.turn.Number % 50 == 0 && this.turn.Cities.Count > 0)
			{
				Log?.Invoke($"to the ship: {AdvancesToShip()} advances: {string.Join(", ", MissingForShip().Select(id => this.hello.Advances.First(a => a.Id == id).Name))}; researching {this.hello.Advances.FirstOrDefault(a => a.Id == this.turn.Civ.Researching)?.Name} {this.turn.Civ.ResearchProgress}/{this.turn.Civ.ResearchCost}");
				World map = this.world!;
				int[] worked = this.turn.Cities.SelectMany(c => Enumerable.Range(0, 20).Where(i => (c.Worked & (1u << i)) != 0).Select(i => map.CitySquares[Place(c)][i])).ToArray();
				int[] land = worked.Where(a => map.IsLand(a)).ToArray();
				Log?.Invoke($"empire: worked {worked.Length} land {land.Length} roads {land.Count(a => map.Has(a, SquareFlags.Road))} irrigated {land.Count(a => map.Has(a, SquareFlags.Irrigation))} mines {land.Count(a => map.Has(a, SquareFlags.Mine))} rail {land.Count(a => map.Has(a, SquareFlags.Railroad))} terrain {string.Join(' ', land.GroupBy(a => map.Terrain[a]).OrderBy(g => g.Key).Select(g => $"{g.Key}:{g.Count()}"))}; settlers {this.turn.Units.Count(u => TypeOf(u).Role == 5)} units {this.turn.Units.Count} food {this.turn.Cities.Sum(c => c.Food)} shields {this.turn.Cities.Sum(c => c.Shields)} trade {this.turn.Cities.Sum(c => c.Trade)} idle {this.turn.Cities.Sum(c => c.Specialists)} hungry {this.turn.Cities.Count(c => c.Food <= 0)} upkeep {Upkeep()} temples {this.turn.Cities.Count(c => HasImprovement(c, "Temple"))} libraries {this.turn.Cities.Count(c => HasImprovement(c, "Library"))} markets {this.turn.Cities.Count(c => HasImprovement(c, "MarketPlace"))}");
			}

			foreach (CityState city in this.turn.Cities.OrderByDescending(c => c.Shields).ToArray())
				Produce(city);

			Buy();
			Spaceship();

			if (Environment.GetEnvironmentVariable("TRR") != null)
				Log?.Invoke($"RES {this.turn.Civ.Researching} {this.turn.Civ.ResearchProgress}/{this.turn.Civ.ResearchCost} gold {this.turn.Civ.Gold} rates {this.turn.Civ.Tax}/{this.turn.Civ.Science}/{this.turn.Civ.Luxury} trade {this.turn.Cities.Sum(c => c.Trade)} science {this.turn.Cities.Sum(c => c.Science)} tax {this.turn.Cities.Sum(c => c.Tax)} upkeep {Upkeep()} lost {this.turn.Cities.Sum(Lost):0} palace {this.turn.Cities.Find(c => HasImprovement(c, "Palace"))?.Name ?? "NONE"} courts {this.turn.Cities.Count(c => HasImprovement(c, "Courthouse"))}");
		}

		private void Update(Turn now)
		{
			NoteLosses(now);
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

			this.explorers.RemoveWhere(id => !alive.Contains(id));

			this.seaBound.RemoveWhere(id => !alive.Contains(id));
			this.workers.RemoveWhere(id => !alive.Contains(id));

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
				var ways = this.world.Walk(Place(at), 400, s => s != to && Blocked(s, careful), closed: TypeOf(at).Role is 6 or 7 ? null : Closed());

				if (MindsZones && !ways.ContainsKey(to))
					ways = this.world.Walk(Place(at), 400, s => s != to && Blocked(s, careful));

				if (!ways.ContainsKey(to))
					return;

				this.travelGoal = to;
				this.travelStep = World.FirstStep(ways, Place(at), to);

				if (!Order(at, "move", this.travelStep).Ok)
					return;
			}
		}

		private bool Blocked(int at, bool careful) => (careful && this.danger[at] > 0 && !IsOwnCity(at)) || IsForeign(at);

		private static readonly bool MindsZones = Environment.GetEnvironmentVariable("ZOC") != "0";

		/// <summary>The steps no unit can make: from a square beside foreign units to another one, unless somebody of one's own is there</summary>
		private Func<int, int, bool>? Closed()
		{
			if (!MindsZones || this.turn.SeenUnits.Count == 0)
				return null;

			bool[] zones = Zones();
			return (from, to) => zones[from] && zones[to] && !HasOwn(to);
		}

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

			if (IsSea(Place(unit)) || ((this.seaBound.Contains(unit.Id) || (Place(unit) == this.port && !this.sites.ContainsKey(unit.Id))) && GoOverseas(unit)))
				return;

			if (this.turn.Cities.Count == 0 && this.turn.Number > 0 && this.world.SiteValue(Place(unit), this.use) > 0 && Order(unit, "found_city").Ok)
				return;

			for (int i = 0; i < 6 && Find(index) is UnitState settler && settler.MovesLeft > 0; i++)
			{
				int at = Place(settler);
				var ways = this.world.Walk(at, 60, s => Blocked(s, true), closed: Closed());
				int site = this.jobs.ContainsKey(settler.Id) || IsWorker(settler) ? -1 : BestSite(settler, ways);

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
					this.jobs.Remove(settler.Id);
					JoinCity(settler, ways);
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

		// the settlers that improve the land and found no cities
		private readonly HashSet<int> workers = new();
		private static readonly double HungryWater = double.Parse(Environment.GetEnvironmentVariable("HUW") ?? "1");
		private static double WorkerShare => double.Parse(Environment.GetEnvironmentVariable("WSH") ?? "0.2");

		private static int WorkersFrom => int.Parse(Environment.GetEnvironmentVariable("WFR") ?? "80");

		private static readonly int PoorFrom = int.Parse(Environment.GetEnvironmentVariable("POF") ?? "50");
		private static readonly double PoorTrade = double.Parse(Environment.GetEnvironmentVariable("POT") ?? "1.1");
		private static readonly double PoorShare = double.Parse(Environment.GetEnvironmentVariable("POS") ?? "0.4");

		/// <summary>Away from the sea and the rivers there is no trade without roads, and without trade no science</summary>
		private bool Poor => this.turn.Number >= PoorFrom && this.turn.Cities.Sum(c => c.Trade) < PoorTrade * this.turn.Cities.Sum(c => c.Size);

		private int WorkersWanted => this.turn.Cities.Count < 3 ? 0 : (int)Math.Ceiling(this.turn.Cities.Count * (Poor ? PoorShare : this.turn.Number < WorkersFrom ? 0 : WorkerShare));

		private bool IsWorker(UnitState settler)
		{
			if (this.workers.Contains(settler.Id))
				return true;

			if (this.workers.Count >= WorkersWanted || this.sites.ContainsKey(settler.Id) || this.seaBound.Contains(settler.Id))
				return false;

			this.workers.Add(settler.Id);
			return true;
		}

		/// <summary>Settlers without work cost food and shields; as citizens they earn them.</summary>
		private void JoinCity(UnitState settler, Dictionary<int, (int Cost, int From)> ways)
		{
			if ((this.workers.Contains(settler.Id) && this.turn.Number < PeaceFrom) || this.turn.Number < 150 || (this.overseas.Exists(o => o.Role == "settle") && this.turn.Number < PeaceFrom))
				return;

			CityState? city = this.turn.Cities.Where(c => c.Size < 9 && c.Food >= 1 && ways.ContainsKey(Place(c))).MinBy(c => ways[Place(c)].Cost + c.Size * 3);

			if (city == null)
				return;

			Travel(settler, Place(city), true);

			if (Find(settler.Index) is UnitState there && Place(there) == Place(city) && there.MovesLeft > 0)
				Order(there, "found_city");
		}

		private readonly HashSet<int> badSites = new();
		private readonly HashSet<(int, string)> badJobs = new();

		private int BestSite(UnitState? unit, Dictionary<int, (int Cost, int From)> ways, List<int>? more = null)
		{
			int best = -1;
			double bestValue = 0;
			int[] taken = this.sites.Where(s => s.Key != unit?.Id).Select(s => s.Value).Concat(more ?? []).ToArray();
			HashSet<int> close = new();

			foreach (int city in this.turn.Cities.Select(Place).Concat(this.turn.SeenCities.Select(c => this.world.At(c.X, c.Y))).Concat(taken))
				foreach ((int square, int _) in this.world.Around(city, CitySpace - 1))
					close.Add(square);

			foreach ((int at, (int cost, int _)) in ways)
			{
				if (close.Contains(at) || this.badSites.Contains(at) || this.world.Place(at)[1] is < 2 or > 47)
					continue;

				double value = this.world.SiteValue(at, this.use);

				if (value < SiteLimit)
					continue;

				value -= cost * (this.turn.Cities.Count == 0 ? 3.0 : 0.8);

				if (value > bestValue || best < 0)
					(best, bestValue) = (at, value);
			}

			return best;
		}

		private static readonly int CitySpace = int.Parse(Environment.GetEnvironmentVariable("SPA") ?? "1");
		private static readonly double Workers = double.Parse(Environment.GetEnvironmentVariable("WOR") ?? "0.5");
		private static readonly bool Forests = Environment.GetEnvironmentVariable("FOR") != "0";
		private static readonly double SiteLimit = double.Parse(Environment.GetEnvironmentVariable("SIT") ?? "20");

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
				bool barren = Forests && city.Yields is int[]?[] land && land.Sum(y => y?[1] ?? 0) < 4 + city.Size / 2;

				for (int i = 0; i < squares.Length; i++)
				{
					int at = squares[i];

					// a forest where nothing else makes shields
					if (barren && i < 20 && at >= 0 && this.world.Terrain[at] == 2 && city.Yields![i] is int[] bare && bare[1] == 0 && !taken.Contains(at) &&
						ways.TryGetValue(at, out var there) && !this.world.Has(at, SquareFlags.City) && !this.world.Has(at, SquareFlags.Irrigation) && !this.badJobs.Contains((at, "mine")))
					{
						double worth = 14 / (10 + there.Cost / 3.0 + 1);

						if (worth > bestValue)
							(best, bestValue) = ((at, "mine"), worth);
					}

					if (at < 0 || !this.world.IsLand(at) || taken.Contains(at) || !ways.TryGetValue(at, out var way) || at == Place(city))
						continue;

					double worked = (city.Worked & (1u << i)) != 0 ? 1.0 : 0.35;

					foreach ((string work, double value, int turns) in Works(at, despotism))
					{
						double worth = value * worked * (work == "irrigation" && city.Food <= 1 ? HungryWater : 1) / (turns + way.Cost / 3.0 + 1);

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
		private static readonly bool FastGuards = Environment.GetEnvironmentVariable("FGU") != "0";

		/// <summary>Of a kind far behind the best the civilization can build</summary>
		private static readonly int StrongFrom = int.Parse(Environment.GetEnvironmentVariable("STF") ?? "150");
		private static readonly double WallsWorth = double.Parse(Environment.GetEnvironmentVariable("WAL") ?? "25");

		// (after 200 turns the others turn against a human who is ahead)
		private bool StrongBorders => this.turn.Number >= StrongFrom;

		private bool IsOld(UnitState unit) => (StrongBorders && TypeOf(unit).Defense < Math.Min(this.bestDefense, 3) &&
			this.turn.Cities.Find(c => Place(c) == Place(unit)) is CityState at && IsBorder(at)) || TypeOf(unit).Defense * 2 < this.bestDefense && (!Veterans || this.danger[Place(unit)] > 0 || IsFrontier(Place(unit)));

		private static readonly bool Veterans = Environment.GetEnvironmentVariable("VET") != "0";

		/// <summary>Beside the land of others, where an attack can come any day</summary>
		private bool IsFrontier(int at) => this.turn.Cities.Find(c => Place(c) == at) is CityState city && city.Shields >= 3 && IsBorder(city);

		private static readonly bool Mobilizes = Environment.GetEnvironmentVariable("MOB") == "1";
		private static readonly double MobilizeTax = double.Parse(Environment.GetEnvironmentVariable("MOT") ?? "0.6");

		/// <summary>A city at the border that is not ready for the wars after turn 200</summary>
		private bool Unready(CityState city) => Mobilizes && StrongBorders && Knows("Gunpowder") && IsBorder(city) && Garrison(Place(city)) < 2;

		private static readonly int AlarmTurns = int.Parse(Environment.GetEnvironmentVariable("KEP") ?? "0");
		private static readonly int MostGuards = int.Parse(Environment.GetEnvironmentVariable("GMX") ?? "4");

		// the last turn a foreign unit threatened each city, and how many guards that called for
		private readonly Dictionary<int, (int Turn, int Guards)> alarms = new();

		/// <summary>The guards a city keeps: foreign units come and go, and a guard sent home today is missed in a few turns</summary>
		private int KeptGuards(CityState city)
		{
			int wanted = WantedGuards(city);

			if (AlarmTurns == 0)
				return wanted;

			return this.alarms.TryGetValue(city.Index, out var alarm) && this.turn.Number - alarm.Turn <= AlarmTurns ? Math.Max(wanted, alarm.Guards) : wanted;
		}

		private static readonly int SharedLandGuards = int.Parse(Environment.GetEnvironmentVariable("SLG") ?? "80");
		private static readonly int SharedLandReach = int.Parse(Environment.GetEnvironmentVariable("SLR") ?? "15");

		private int WantedGuards(CityState city)
		{
			int at = Place(city);
			int wanted = this.turn.Number > 110 && ((IsBorder(city) && (Mobilizes && StrongBorders || !HasImprovement(city, "City Walls"))) || HasImprovement(city, "Palace")) ? 2 : 1;

			// (a rival on the same land comes sooner or later, and a city falls with its only guard)
			if (wanted == 1 && SharedLandGuards > 0 && this.turn.Number >= SharedLandGuards && city.Size >= 2 && this.turn.SeenCities.Exists(c => c.Owner != 0 && !AtPeace(c.Owner) &&
				this.world.Region[this.world.At(c.X, c.Y)] == this.world.Region[at] && Math.Abs(c.Y - city.Y) <= SharedLandReach && Math.Min(Math.Abs(c.X - city.X), 80 - Math.Abs(c.X - city.X)) <= SharedLandReach))
			{
				wanted = 2;
			}

			if (this.danger[at] > 0)
				wanted++;

			if (this.danger[at] >= 6)
				wanted++;

			wanted = Math.Min(wanted, MostGuards);

			if (this.danger[at] > 0 && (!this.alarms.TryGetValue(city.Index, out var last) || last.Turn < this.turn.Number || last.Guards < wanted))
				this.alarms[city.Index] = (this.turn.Number, wanted);

			return wanted + (HasImprovement(city, "Palace") ? this.turn.Civ.Spaceship.Launched ? 3 : ShipTime || Hoarding ? CapitalGuards : 0 : 0);
		}

		private readonly Dictionary<int, (int Turn, bool Border)> borders = new();

		/// <summary>Another civilization's city or land is within a few days' march</summary>
		private bool IsBorder(CityState city)
		{
			if (!this.borders.TryGetValue(city.Index, out var known))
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

			if (IsShip(unit))
			{
				MoveShip(unit);
				return;
			}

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

			if (type.Role == 6)
			{
				MoveDiplomat(unit);
				return;
			}

			if (Statecraft && Parley(unit))
				return;

			if (IsSoldier(unit) || this.marching.Contains(unit.Id))
			{
				MoveSoldier(unit);
				return;
			}

			// the scout keeps scouting
			if (this.explorers.Contains(unit.Id) || (this.explorers.Count < Scouts && this.turn.Number < 150 && (here == null || this.danger[at] == 0) && HasFrontier(at)))
			{
				if (Explore(unit))
				{
					this.explorers.Add(unit.Id);
					return;
				}

				this.explorers.Remove(unit.Id);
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
				var ways = this.world.Walk(at, 60, s => Blocked(s, false), closed: Closed());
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

				// nobody needs it and it costs a shield each turn
				if (here != null && this.danger[at] == 0 && this.sites.Count == 0 && this.turn.Civ.Government > Despotism && !this.marching.Contains(unit.Id) &&
					Garrison(at) > WantedGuards(here) && at != this.rally)
				{
					Order(unit, "disband");
					return;
				}
			}

			if (Attack(unit))
				return;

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
				var ways = this.world.Walk(at, 75, s => Blocked(s, true), closed: Closed());
				int goal = -1, bestCost = int.MaxValue;

				foreach ((int square, (int cost, int _)) in ways)
				{
					if (square == at)
						continue;

					int price = this.world.Hut[square] ? cost - HutPull : this.world.Near[square].Any(n => this.world.Terrain[n] < 0) ? cost : int.MaxValue;

					if (price < bestCost)
						(goal, bestCost) = (square, price);
				}

				if (goal < 0)
					return i > 0;

				int step = World.FirstStep(ways, at, goal);
				bool hut = this.world.Hut[step];
				int techs = this.turn.Civ.Advances.Length, cities = this.turn.Cities.Count, gold = this.turn.Civ.Gold;

				if (!Order(scout, "move", step).Ok)
					return i > 0;

				if (hut && Log != null)
				{
					Turn after = this.game.State();
					Log.Invoke($"HUT {(after.Civ.Advances.Length > techs ? "advance" : after.Cities.Count > cities ? "city" : after.Civ.Gold > gold ? "gold" : after.Units.Exists(u => u.Id == unit.Id) ? "soldiers" : "lost")}, {this.world.Hut.Count(h => h) - 1} more known");
				}
			}

			return true;
		}

		#region Diplomats

		private readonly HashSet<int> robbed = new();
		private readonly Dictionary<int, int> metOn = new();
		private readonly Dictionary<int, (int Price, int Turn)> prices = new();
		private int missionCity = -1, missionTries = 0;

		private Other? CivOf(int id) => this.turn.Others.Find(o => o.Civ == id);

		/// <summary>What a diplomat can do in the cities it can reach, the most useful first.</summary>
		private IEnumerable<(int City, string Role)> Missions(int from)
		{
			HashSet<int> cities = this.turn.SeenCities.Where(c => c.Owner != 0).Select(c => this.world.At(c.X, c.Y)).ToHashSet();
			var ways = this.world.Walk(from, 120, s => !cities.Contains(s) && IsForeign(s));

			return this.turn.SeenCities.Where(c => c.Owner != 0 && ways.ContainsKey(this.world.At(c.X, c.Y))).Select(c =>
			{
				int at = this.world.At(c.X, c.Y);
				string role = Mission(c.Owner, at, c.Size);
				double value = role switch { "sue" => 200, "steal" => 100, "meet" => Envoys ? 130 : 80, "incite" => 60, _ => 0 } - ways[at].Cost / 3.0;
				return (at, role, value);
			}).Where(m => m.role != "").OrderByDescending(m => m.value).Select(m => (m.at, m.role));
		}

		private static readonly bool Envoys = Environment.GetEnvironmentVariable("ENV") == "1";
		private static readonly int EnvoyFrom = int.Parse(Environment.GetEnvironmentVariable("ENF") ?? "60");

		/// <summary>A leader talks again only 16 turns after the last time</summary>
		private bool MeetingDue(int owner) => this.turn.Number >= EnvoyFrom && !IsEnemy(owner) && this.turn.Number - this.metOn.GetValueOrDefault(owner, -99) >= 16;

		private static readonly int Raiders = int.Parse(Environment.GetEnvironmentVariable("RAI") ?? "8");

		/// <summary>A diplomat takes an advance out of each foreign city once, for a fraction of what finding it costs</summary>
		private int? ForTheRaids(CityState city, UnitType[] units)
		{
			if (Raiders == 0 || city.Shields < 1 || this.danger[Place(city)] > 0 || units.FirstOrDefault(u => u.Role == 6) is not UnitType diplomat)
				return null;

			int region = this.world.Region[Place(city)];
			int byLand = this.targets.Count(t => t.Role is "steal" or "sue" && this.world.Region[t.City] == region);
			int bySea = Ships > 0 && this.port >= 0 && this.world.Region[this.port] == region ? this.overseas.Count(o => o.Role == "steal") : 0;
			int coming = this.turn.Units.Count(u => TypeOf(u).Role == 6) + this.turn.Cities.Count(c => c.Index != city.Index && c.Building.UnitType == diplomat.Id);

			return coming < Math.Min(byLand + bySea, Raiders) ? diplomat.Id : null;
		}

		private string Mission(int owner, int at, int size)
		{
			bool peace = CivOf(owner)?.Peace ?? false;
			bool republic = this.turn.Civ.Government >= Republic;

			// (peace with who takes this civilization's cities is worth more than an advance)
			if (Statecraft && !peace && LosingTo(owner) && this.turn.Number - this.metOn.GetValueOrDefault(owner, -99) >= 8)
				return "sue";

			// (a leader who knows no more than this civilization exchanges one advance after another)
			if (Envoys && MeetingDue(owner))
				return "meet";

			// (the senate forbids it in peace)
			if (!this.robbed.Contains(at) && !(peace && republic))
				return "steal";

			if (!peace && this.turn.Number - this.metOn.GetValueOrDefault(owner, -99) > 12)
				return "meet";

			if (this.prices.TryGetValue(at, out var price) && this.turn.Number - price.Turn < 40 ? price.Price * (peace ? 2 : 1) <= this.turn.Civ.Gold :
				this.turn.Civ.Gold > size * 90 * (peace ? 2 : 1))
			{
				return "incite";
			}

			return "";
		}

		private void MoveDiplomat(UnitState unit)
		{
			int index = unit.Index;

			// (the ship moves it)
			if (IsSea(Place(unit)))
				return;

			for (int i = 0; i < 4 && Find(index) is UnitState diplomat && diplomat.MovesLeft > 0; i++)
			{
				(int city, string role) = Missions(Place(diplomat)).FirstOrDefault((-1, ""));

				if (city < 0)
				{
					if (!GoOverseas(diplomat) && IsOwnCity(Place(diplomat)) && diplomat.Orders != 3)
						Order(diplomat, "sentry");
					return;
				}

				(this.missionCity, this.missionTries) = (city, 0);
				int before = Place(diplomat);
				Travel(diplomat, city, false);
				this.missionCity = -1;

				if (Find(index) is UnitState left && Place(left) == before)
					return;
			}
		}

		private int AnswerDiplomat(Question question)
		{
			SeenCity? city = this.turn.SeenCities.Find(c => this.world.At(c.X, c.Y) == this.missionCity);
			string role = city == null ? "embassy" : Mission(city.Owner, this.missionCity, city.Size);

			if (++this.missionTries > 1 && role == "steal")
				role = "meet";

			if (role == "sue")
				role = "meet";

			if (role == "steal")
			{
				this.robbed.Add(this.missionCity);
				Log?.Invoke($"theft: {city!.Name} of {city.Owner}, {this.turn.Civ.Advances.Length} advances");
			}
			else if (role == "meet" && city != null)
			{
				this.metOn[city.Owner] = this.turn.Number;
				Log?.Invoke($"envoy meets {city.Owner}; options {string.Join(' ', question.Options.Select(o => o.Role + (o.Disabled ? "-" : "")))}");
			}
			else if (role == "incite")
				this.prices[this.missionCity] = (9999, this.turn.Number);

			Option? option = question.Options.Find(o => o.Role == role && !o.Disabled) ?? question.Options.Find(o => o.Role == "embassy" && !o.Disabled) ??
				question.Options.Find(o => o.Role == "investigate");
			return option?.Id ?? question.Default;
		}

		private int AnswerIncite(Question question)
		{
			SeenCity? city = this.turn.SeenCities.Find(c => this.world.At(c.X, c.Y) == this.missionCity);
			int price = question.Gold ?? 9999;
			this.prices[this.missionCity] = (price, this.turn.Number);

			if (city == null || price > 150 + city.Size * 250)
				return question.WithRole("cancel");

			// (twice the price keeps the peace)
			bool peace = CivOf(city.Owner)?.Peace ?? false;
			Option? option = question.Options.Find(o => o.Role == (peace ? "subvert" : "incite"));
			return option?.Id ?? question.WithRole("cancel");
		}

		#endregion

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

			if (wonder != null && (bestValue < 60 || wonder.Index == this.greatWorkCity || Builds(wonder, "Apollo Program")) && wonder.Index != home && ways.ContainsKey(Place(wonder)))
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
			if (this.festival && city.Size >= 3 && Celebrate(city))
				return;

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

		private bool festival = false;
		private int festivalSince = -999, festivalPeople = 0;
		private static readonly int FestivalsFrom = int.Parse(Environment.GetEnvironmentVariable("FEF") ?? "999");
		private static readonly int FestivalsEvery = int.Parse(Environment.GetEnvironmentVariable("FEI") ?? "40");
		private static readonly double FestivalSize = double.Parse(Environment.GetEnvironmentVariable("FES") ?? "6");

		/// <summary>
		/// In a republic a city that celebrates grows by a citizen every turn it has food to spare: now and then all the trade goes
		/// into luxuries, as long as the cities grow by it.
		/// </summary>
		private void PlanFestival()
		{
			int people = this.turn.Cities.Sum(c => c.Size), cities = this.turn.Cities.Count, since = this.turn.Number - this.festivalSince;

			if (this.festival)
			{
				// (the first turn begins the celebration, the next ones bring the citizens)
				if (this.turn.Civ.Government < Republic || this.turn.Civ.Gold < Upkeep() || since > 15 || (since > 2 && people - this.festivalPeople < Math.Max(1, cities / 5)))
				{
					this.festival = false;
					Log?.Invoke($"festival: over after {since} turns, {people} citizens");
				}
			}
			else if (this.turn.Civ.Government >= Republic && this.turn.Number >= FestivalsFrom && since >= FestivalsEvery && cities >= 3 && !ShipTime &&
				people < cities * FestivalSize && this.turn.Civ.Gold >= Upkeep() * 4)
			{
				(this.festival, this.festivalSince) = (true, this.turn.Number);
				Log?.Invoke($"festival: begins with {people} citizens in {cities} cities");
			}

			this.festivalPeople = people;
		}

		/// <summary>As many entertainers as it takes for half of the citizens to be happy and none unhappy, with food left over</summary>
		private bool Celebrate(CityState city)
		{
			for (int entertainers = 0; entertainers <= city.Size / 2; entertainers++)
			{
				if (Do(new BotAction { Action = "arrange", City = city.Index, Index = entertainers, Squares = BestSquares(city, city.Size - entertainers) }).City is not CityState now)
					return false;

				if (now.Unhappy == 0 && now.Happy >= (now.Size + 1) / 2 && now.Food >= 1)
					return true;

				city = now;
			}

			return false;
		}

		/// <summary>The squares that give a city the most, with food enough for it to grow while it is small.</summary>
		private uint? BestSquares(CityState city, int citizens)
		{
			if (city.Yields is not int[]?[] yields)
				return null;

			int eaten = Enumerable.Range(0, 21).Where(i => (city.Worked & (1u << i)) != 0 && yields[i] != null).Sum(i => yields[i]![0]) - city.Food;
			int surplus = city.Size < 3 ? EarlyFood : city.Size < 8 && this.turn.Civ.Government > Monarchy ? 3 : city.Size < 6 ? 1 : city.Unhappy > 0 || (city.Size >= 10 && !HasImprovement(city, "Aqueduct")) ? 0 : 1;

			// one more citizen would only be one more entertainer
			if (city.Size >= 4 && (Grows ? city.Specialists > 1 : city.Specialists > 0 || (city.Unhappy > 0 && city.Unhappy >= city.Happy)))
				surplus = 0;

			if (this.festival)
				surplus = 1;

			if (Balance && this.turn.Civ.Government > Despotism)
				return BalancedSquares(city, yields, citizens, eaten, surplus);

			// (shields are scarcest: they count for more while a city has few)
			double shield = city.Shields < 2 + city.Size ? EarlyShields : 2.2, trade = this.turn.Number < 60 ? 0.8 : 1.3;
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

		private static readonly bool Balance = Environment.GetEnvironmentVariable("BAL") != "0";
		private static readonly double ShieldA = double.Parse(Environment.GetEnvironmentVariable("SHA") ?? "5");
		private static readonly double ShieldB = double.Parse(Environment.GetEnvironmentVariable("SHB") ?? "3");
		private static readonly double TradeWorth = double.Parse(Environment.GetEnvironmentVariable("TRA") ?? "1.5");
		private static readonly double FoodWorth = double.Parse(Environment.GetEnvironmentVariable("FOO") ?? "5");

		/// <summary>The squares with the best mix: the first shields and the first food left over count the most, and each further one less.</summary>
		private uint BalancedSquares(CityState city, int[]?[] yields, int citizens, int eaten, int surplus)
		{
			int[] squares = Enumerable.Range(0, 20).Where(i => yields[i] != null).ToArray();
			int used = Enumerable.Range(0, 21).Where(i => (city.Worked & (1u << i)) != 0 && yields[i] != null).Sum(i => yields[i]![1]) - city.Shields;
			int food = (yields[20]?[0] ?? 0) - eaten, shields = (yields[20]?[1] ?? 0) - used;
			double trade = this.turn.Number < 60 ? Math.Min(TradeWorth, 0.8) : TradeWorth;
			List<int> chosen = new();

			double Value(int f, int s, int t)
			{
				double value = t * trade;

				value += f < 0 ? f * 14 : Math.Min(f, surplus) * FoodWorth + Math.Max(0, Math.Min(f - surplus, 2)) * 1.2;
				value += s < 0 ? s * 9 : Math.Min(s, 3) * ShieldA + Math.Clamp(s - 3, 0, city.Size) * ShieldB + Math.Max(0, s - 3 - city.Size) * 1.8;
				return value;
			}

			(int F, int S, int T) sum = (food, shields, 0);

			for (int i = 0; i < citizens && chosen.Count < squares.Length; i++)
			{
				int next = squares.Where(q => !chosen.Contains(q)).MaxBy(q => Value(sum.F + yields[q]![0], sum.S + yields[q]![1], sum.T + yields[q]![2]));

				chosen.Add(next);
				sum = (sum.F + yields[next]![0], sum.S + yields[next]![1], sum.T + yields[next]![2]);
			}

			for (int round = 0; round < 20; round++)
			{
				double bestValue = Value(sum.F, sum.S, sum.T) + 0.01;
				(int Out, int In) swap = (-1, -1);

				foreach (int o in chosen)
				{
					foreach (int q in squares)
					{
						double value = chosen.Contains(q) ? double.MinValue :
							Value(sum.F - yields[o]![0] + yields[q]![0], sum.S - yields[o]![1] + yields[q]![1], sum.T - yields[o]![2] + yields[q]![2]);

						if (value > bestValue)
							(bestValue, swap) = (value, (o, q));
					}
				}

				if (swap.Out < 0)
					break;

				chosen[chosen.IndexOf(swap.Out)] = swap.In;
				sum = (sum.F - yields[swap.Out]![0] + yields[swap.In]![0], sum.S - yields[swap.Out]![1] + yields[swap.In]![1], sum.T - yields[swap.Out]![2] + yields[swap.In]![2]);
			}

			return chosen.Aggregate(0u, (mask, i) => mask | (1u << i));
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

			if (improvement is int wonder && this.hello.Improvements.FirstOrDefault(i => i.Id == wonder)?.Wonder == true && !this.shipWork.ContainsValue(ImprovementID("Apollo Program")))
				this.wonderCity = city.Index;

			Reason = why;

			if (this.turn.Number % 20 == 0)
			{
				string what = unit is int u ? this.hello.UnitTypes[u].Name : this.hello.Improvements.First(i => i.Id == improvement).Name;
				Log?.Invoke($"city: {city.Name} size {city.Size} food {city.Food} shields {city.Shields} ({city.ShieldBox}) trade {city.Trade} guards {Garrison(Place(city))}/{WantedGuards(city)} danger {this.danger[Place(city)]} units {this.turn.Units.Count(x => x.HomeCity == city.Index)}: {what} ({why})");
			}
		}

		private static readonly bool Granaries = Environment.GetEnvironmentVariable("GRA") == "1";
		private static readonly bool Grows = Environment.GetEnvironmentVariable("GRW") == "1";
		private static readonly int LuxuryCap = int.Parse(Environment.GetEnvironmentVariable("LXC") ?? "4");
		private static readonly int CityCap = int.Parse(Environment.GetEnvironmentVariable("CAP") ?? "999");
		private static readonly bool BuyTemples = Environment.GetEnvironmentVariable("TMP0") == "1";

		/// <summary>A city without a shield to start with never gets the temple its unhappy citizens need, unless all of it is bought</summary>
		private bool NeedsTemple(CityState city) => BuyTemples && city.Size >= 2 && Builds(city, "Temple") && (city.Unhappy > 0 || city.Specialists > 0);

		private static readonly bool OnlySupported = Environment.GetEnvironmentVariable("SUP") != "0";

		/// <summary>The city has a shield to spare for one more unit: without it the unit is disbanded on the next turn, and what it cost is lost</summary>
		private bool Supports(CityState city) => !OnlySupported || city.Shields >= 1 || (this.turn.Civ.Government <= Despotism &&
			this.turn.Units.Count(u => u.HomeCity == city.Index && TypeOf(u).Role is not (6 or 7)) < city.Size);

		private (int? Unit, int? Improvement, string Why) Choose(CityState city)
		{
			int at = Place(city);
			int guards = Garrison(at);
			UnitType[] units = city.CanBuild.Units.Select(u => this.hello.UnitTypes[u]).Where(u => u.Role is 6 or 7 || Supports(city)).ToArray();
			bool threatened = this.danger[at] > 0;

			// while nobody threatens, the cheapest will do
			UnitType? guard = units.Where(u => u is { Domain: 0, Role: 1 })
				.OrderByDescending(u => threatened || this.turn.Number > 70 ? u.Defense * 100 - u.Cost : u.Defense * 5 - u.Cost).FirstOrDefault();
			UnitType? settlers = units.FirstOrDefault(u => u.Role == 5);

			// an empty city needs somebody soon, not somebody good
			if (guard != null && guards == 0 && FastGuards && guard.Cost - city.ShieldBox > city.Shields * 4)
				guard = units.Where(u => u is { Domain: 0, Role: 1 } && u.Defense * 2 >= Math.Min(this.bestDefense, 4)).MinBy(u => u.Cost) ?? guard;

			if (guard != null && ((guards == 0 && (this.turn.Number > GuardsFrom || this.explorers.Count > 0)) || ((threatened || Unready(city)) && guards < WantedGuards(city))))
				return (guard.Id, null, "guard");

			if (city.Index == this.palaceCity && city.CanBuild.Improvements.Contains(ImprovementID("Palace")))
				return (null, ImprovementID("Palace"), "a new capital");

			if (this.shipWork.TryGetValue(city.Index, out int work))
				return (null, work, "ship");

			// (a neighbour that can be beaten now is the end of the game when it is left alone)
			if (AllIn && Fighting && this.bySea && (guards > 0 || city.Shields >= 4) && ForTheInvasion(city, units) is int first2)
				return (first2, null, "invasion first");

			if (AllIn && Fighting && this.turn.Cities.Count >= AllInCities && (guards > 0 || city.Shields >= 4) && ForTheArmy(city, units) is int first1)
				return (first1, null, "army first");

			// (an army without a ship is of no use, and the port would go on with soldiers)
			if (ArmyWaits && guards > 0 && ForTheInvasion(city, units) is int ferry)
				return (ferry, null, "ship for the army");

			if (ForTheGreatWork(city, units) is { } great)
				return great;

			// the strong cities send guards to the new ones
			if (guard != null && this.turn.Number > 60 && city.Shields >= 3 && city.Size >= 3)
			{
				int without = this.turn.Cities.Count(c => c.Index != city.Index && c.Shields < 3 && this.world.Region[Place(c)] == this.world.Region[at] && Garrison(Place(c)) == 0) +
					this.sites.Count(t => this.world.Region[t.Value] == this.world.Region[at]);
				int spare = this.guards.Count(t => Find(this.turn.Units.Find(u => u.Id == t.Key)?.Index ?? -1) is UnitState u && Place(u) != t.Value) +
					this.turn.Cities.Count(c => c.Index != city.Index && c.Shields >= 3 && Garrison(Place(c)) > 0 && c.Building.UnitType == guard.Id);

				if (without > spare)
					return (guard.Id, null, "guard for another city");
			}

			int settlersNow = this.turn.Units.Count(u => TypeOf(u).Role == 5);
			int settlersComing = this.turn.Cities.Count(c => c.Index != city.Index && c.Building.UnitType is int t && this.hello.UnitTypes[t].Role == 5);

			// somebody must see the land before it can be settled
			UnitType? scout = units.Where(u => u is { Domain: 0, Attack: > 0 }).OrderBy(u => u.Cost - u.Move * 3).FirstOrDefault();

			if (scout != null && this.explorers.Count < Scouts && !threatened && this.turn.Cities.All(c => c.Index == city.Index || c.Building.UnitType != scout.Id) &&
				this.turn.Units.Count(u => TypeOf(u).Role is 0 or 1) < this.turn.Cities.Count + Scouts && HasFrontier(at) && !this.turn.Civ.Spaceship.Exists)
			{
				return (scout.Id, null, "scout");
			}

			if (Ships == 0 && ForTheFleet(city, units) is int first)
				return (first, null, "ship");

			// a few settlers improve the land from early on: a road is worth as much as a citizen's half
			if (settlers != null && city.Size >= 2 && city.Food >= 1 && this.workers.Count + settlersComing < WorkersWanted)
				return (settlers.Id, null, "land workers");

			if (EarlyApollo && Knows("Space Flight") && !this.turn.Civ.Spaceship.Launched && city.Shields >= 1 &&
				this.shipWork.FirstOrDefault(w => w.Value == ImprovementID("Apollo Program")) is { Value: > 0 } apollo &&
				units.FirstOrDefault(u => u.Role == 7) is UnitType caravans && this.turn.Cities.Find(c => c.Index == apollo.Key) is CityState builder &&
				this.world.Region[Place(builder)] == this.world.Region[at] && builder.ShieldBox + 50 * (this.turn.Units.Count(u => TypeOf(u).Role == 7) +
				this.turn.Cities.Count(c => c.Index != city.Index && c.Building.UnitType == caravans.Id)) < 600)
			{
				return (caravans.Id, null, "caravan for the wonder");
			}

			if ((Hoarding || (EarlyApollo && ShipTime && !this.turn.Civ.Spaceship.Launched)) && guards >= Math.Min(WantedGuards(city), ShipTime ? 2 : 9))
			{
				Improvement? store = city.CanBuild.Improvements.Select(id => this.hello.Improvements.First(i => i.Id == id))
					.Where(i => i.Cost > city.ShieldBox + city.Shields && Key(i.Name) is not ("ssstructural" or "sscomponent" or "ssmodule"))
					.MaxBy(i => (HasImprovement(city, "Palace") && Key(i.Name) == "citywalls" ? 5000 : 0) + i.Cost);

				if (store != null)
					return (null, store.Id, "saving for the ship");
			}

			if (guards > 0 && ForTheRaids(city, units) is int thief)
				return (thief, null, "thief");

			if (this.turn.Number >= BasicsFrom && (city.Size >= 3 || (BuyTemples && city.Size == 2 && city.Unhappy > 0)) && guards > 0 && BestImprovement(city, true) is int basic)
				return (null, basic, "basics");

			// (half of the cities go on settling)
			bool affords = this.turn.Number < 150 || city.Shields >= UnitShields;
			int? soldier = affords && this.turn.Number < PeaceFrom ? ForTheArmy(city, units) : null;

			if (soldier != null && (Rushing ? city.Index % 4 < ArmyShare : city.Index % 2 == 0))
				return (soldier, null, "army");

			if (settlers != null && (city.Size >= 2 || city.Food > 0) && (this.turn.Number < 150 || (city.Food > 0 && city.Shields > 0 && settlersNow < 3 + this.turn.Cities.Count / 3)) && HasSite(city, settlersComing))
			{
				int travelling = this.sites.Count;

				if (travelling + settlersComing < Math.Max(3, this.turn.Cities.Count))
				{
					// a city of one citizen would be given up: its shields wait
					if (city.Size > 1 || city.ShieldBox + city.Shields + 4 < settlers.Cost)
						return (settlers.Id, null, "settlers");

					Improvement? wait = city.CanBuild.Improvements.Select(id => this.hello.Improvements.First(i => i.Id == id))
						.Where(i => i.Cost > city.ShieldBox + city.Shields).MaxBy(i => i.Cost);

					if (wait != null)
						return (null, wait.Id, "waiting");

					if (guard != null)
						return (guard.Id, null, "guard instead of settlers");
				}
			}

			if (guard != null && guards < WantedGuards(city) && this.turn.Number > GuardsFrom)
				return (guard.Id, null, "guard");

			if (soldier != null)
				return (soldier, null, "army");

			if (settlers != null && city.Size >= 3 && settlersNow + settlersComing < Math.Max(1, this.turn.Cities.Count * Workers) && city.Food >= 1)
				return (settlers.Id, null, "workers");

			// the land here is full, but not the world
			if (Colonies && affords && settlers != null && this.turn.Number < PeaceFrom && city.Size >= 3 && city.Food >= 0 && this.port >= 0 && this.world.Region[at] == this.world.Region[this.port] && Ships > 0 &&
				Math.Min(this.overseas.Count(o => o.Role == "settle") / 2, Ships * 3) > SeaBound(5) + settlersComing)
			{
				return (settlers.Id, null, "colonists");
			}

			if (ForTheInvasion(city, units) is int forTheInvasion)
				return (forTheInvasion, null, "invasion");

			if (ForTheFleet(city, units) is int forTheFleet)
				return (forTheFleet, null, "fleet");

			// diplomats bring advances and peace, and buy cities
			if (units.FirstOrDefault(u => u.Role == 6) is UnitType diplomat && city.Shields >= 2 && this.turn.Number > DiplomatsFrom &&
				this.turn.Units.Count(u => TypeOf(u).Role == 6) + this.turn.Cities.Count(c => c.Index != city.Index && c.Building.UnitType == diplomat.Id) <
				Math.Min(1 + this.turn.Cities.Count / 3, Math.Max(1, this.targets.Count)) && Missions(at).Any())
			{
				return (diplomat.Id, null, "diplomat");
			}

			// everybody helps the Apollo Program
			if (units.FirstOrDefault(u => u.Role == 7) is UnitType helper && Knows("Space Flight") && city.Index != this.wonderCity && city.Shields >= 4 &&
				this.turn.Cities.Exists(c => c.Index == this.wonderCity && Builds(c, "Apollo Program") && c.ShieldBox + 50 *
					this.turn.Units.Count(u => TypeOf(u).Role == 7) < 600))
			{
				return (helper.Id, null, "caravan for the wonder");
			}

			if (BestImprovement(city, false) is int best)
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

		// what lets a city grow and brings science
		private static readonly string[] Basics = ["temple", "courthouse", "library", "marketplace", "aqueduct", "colosseum", "university", "bank", "factory", "citywalls"];
		private static readonly int BasicsFrom = int.Parse(Environment.GetEnvironmentVariable("BAS") ?? "120");
		private static readonly int UnitShields = int.Parse(Environment.GetEnvironmentVariable("USH") ?? "-99");

		private int? BestImprovement(CityState city, bool basics)
		{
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

				if (basics && (improvement.Wonder || !(Basics.Contains(name(improvement)) || (Granaries && name(improvement) == "granary"))))
					continue;

				double worth = Worth(city, improvement);

				if (improvement.Upkeep > 0 && upkeep + improvement.Upkeep > budget && this.danger[Place(city)] == 0 && name(improvement) != "marketplace")
					continue;

				int left = Math.Max(1, improvement.Cost - city.ShieldBox);
				double value = worth / (left + 15);

				// far too large for this city
				if (left > Math.Max(city.Shields, 1) * 50)
					value *= 0.2;

				if (value > bestValue)
					(best, bestValue) = (id, value);
			}

			return best >= 0 ? best : null;
		}

		private static int BurdenFrom => int.Parse(Environment.GetEnvironmentVariable("BUR") ?? "8");
		private static readonly bool LateBurdens = Environment.GetEnvironmentVariable("LAT") != "0";
		private static int ScoutUntil => int.Parse(Environment.GetEnvironmentVariable("SCU") ?? "25");

		/// <summary>A small city early in the game can lose all its shields to units: in Despotism it supports only as many as it has citizens.</summary>
		private void DropBurdens()
		{
			if (this.turn.Number < BurdenFrom || (this.turn.Number > 200 && !LateBurdens) || this.turn.Cities.Count == 0)
				return;

			foreach (CityState city in this.turn.Cities.Where(c => c.Shields <= (this.turn.Number > 100 ? 5 : 3)).ToArray())
			{
				UnitState[] homed = this.turn.Units.Where(u => u.HomeCity == city.Index).ToArray();
				int paid = homed.Length - (this.turn.Civ.Government <= Despotism ? city.Size : 0);

				if (paid <= 0)
					continue;

				UnitState? burden = homed.Where(u => TypeOf(u) is { Role: 0 or 1, Domain: 0 } && !this.marching.Contains(u.Id) && IsBurden(u, city))
					.OrderBy(u => TypeOf(u).Defense).FirstOrDefault();

				if (burden != null)
				{
					Log?.Invoke($"burden: {TypeOf(burden).Name} of {city.Name} disbanded at {Where(Place(burden))}");
					Order(burden, "disband");
				}
			}
		}

		/// <summary>Another civilization without a treaty is on this land</summary>
		private bool HostileLand(int at) =>
			this.turn.SeenCities.Exists(c => c.Owner != 0 && !AtPeace(c.Owner) && this.world.Region[this.world.At(c.X, c.Y)] == this.world.Region[at]) ||
			this.turn.SeenUnits.Exists(u => u.Owner != 0 && !AtPeace(u.Owner) && this.world.Region[this.world.At(u.X, u.Y)] == this.world.Region[at]);

		private bool IsBurden(UnitState unit, CityState home)
		{
			int at = Place(unit);

			if (this.turn.Number >= PeaceFrom && IsSoldier(unit))
				return true;

			// attackers wait for the next campaign only while there is one
			if (LateBurdens && IsSoldier(unit) && this.turn.Civ.Government > Despotism)
				return this.target < 0;

			if (this.danger[Place(home)] > 0 || (HostileLand(Place(home)) && (!LateBurdens || this.turn.Number < 100)))
				return false;

			// (one more than this city needs is about to leave for a city that has none)
			if (this.turn.Number >= 100 && IsGuard(unit) && !IsOld(unit) && this.turn.Cities.Exists(c => this.world.Region[Place(c)] == this.world.Region[at] && Garrison(Place(c)) == 0))
				return false;

			if (this.turn.Cities.Find(c => Place(c) == at) is CityState city)
				return this.turn.Units.Count(u => TypeOf(u) is { Role: 0 or 1, Domain: 0 } && Place(u) == at) > KeptGuards(city);

			// (a scout is worth its shield until the land around is known)
			return this.explorers.Contains(unit.Id) ? this.turn.Number > ScoutUntil : !this.guards.ContainsKey(unit.Id);
		}

		private bool HasFrontier(int from) =>
			this.world.Walk(from, 60, s => Blocked(s, true)).Keys.Any(at => this.world.Near[at].Any(n => this.world.Terrain[n] < 0));

		/// <summary>There is a site for one more settler, after those on their way and those the other cities build.</summary>
		private bool HasSite(CityState city, int coming)
		{
			if (this.turn.Cities.Count + coming >= CityCap)
				return false;

			var ways = this.world.Walk(Place(city), 45, s => Blocked(s, true), closed: Closed());
			int waiting = SiteCount ? coming + this.turn.Units.Count(u => TypeOf(u).Role == 5 && !this.sites.ContainsKey(u.Id) && !this.workers.Contains(u.Id) && !this.seaBound.Contains(u.Id)) : 0;
			List<int> given = new();

			for (int i = 0; i <= waiting; i++)
			{
				int site = BestSite(null, ways, given);

				if (site < 0)
					return false;

				given.Add(site);
			}

			return true;
		}

		private static bool SiteCount => Environment.GetEnvironmentVariable("SCT") != "0";

		private static readonly bool NewCapital = Environment.GetEnvironmentVariable("PAL") != "0";
		private int palaceCity = -1;

		/// <summary>
		/// Without a capital most of the trade goes to corruption: a city in the middle of the others, that can build it soon and is
		/// not at the border, gets a new palace.
		/// </summary>
		private void PlanCapital()
		{
			if (!NewCapital || this.turn.Cities.Count < 2 || this.turn.Cities.Exists(c => HasImprovement(c, "Palace")))
			{
				this.palaceCity = -1;
				return;
			}

			if (this.turn.Cities.Exists(c => c.Index == this.palaceCity))
				return;

			int cost = this.hello.Improvements.First(i => i.Id == ImprovementID("Palace")).Cost;

			double Rank(CityState city)
			{
				Dictionary<int, int> steps = this.world.Around(Place(city), 40).ToDictionary(a => a.At, a => a.Steps);

				return this.turn.Cities.Average(c => Math.Min(steps.GetValueOrDefault(Place(c), 40), 40)) * 2 + Math.Min(120, Math.Max(0, cost - city.ShieldBox) / Math.Max(1.0, city.Shields)) +
					(IsBorder(city) ? 10 : 0);
			}

			this.palaceCity = this.turn.Cities.MinBy(Rank)!.Index;
			Log?.Invoke($"palace: a new capital at {this.turn.Cities.Find(c => c.Index == this.palaceCity)!.Name}");
		}

		private static readonly bool Courts = Environment.GetEnvironmentVariable("COU") != "0";

		/// <summary>The trade of a city that goes to corruption, about</summary>
		private double Lost(CityState city)
		{
			double earned = (city.Tax / (HasImprovement(city, "MarketPlace") ? 1.5 : 1) + city.Science / (HasImprovement(city, "Library") ? 1.5 : 1)) *
				10 / Math.Max(1, this.turn.Civ.Tax + this.turn.Civ.Science);

			return Math.Max(0, city.Trade - earned);
		}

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
				"granary" => Granaries ? city.Size < 9 && city.Food >= 1 ? 5 : 0 : city.Size < 8 && city.Food >= 2 ? 1.8 : 0,
				"aqueduct" => city.Size >= 10 && city.Food > 0 ? 12 : 0,
				"courthouse" => Courts ? Lost(city) * 0.5 : 0,
				"citywalls" => threatened ? 16 : IsBorder(city) && this.turn.Number > 60 ? StrongBorders ? WallsWorth : 6 : 0,
				"colosseum" => unhappy && city.Size >= 5 ? citizen * 3 : 0,
				"cathedral" => unhappy && city.Size >= 5 ? citizen * 3.5 : 0,
				"factory" => ShipTime ? 0 : city.Shields * 0.5 * 1.6,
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

		// the parts chosen since the turn began: several can be finished at once
		private readonly int[] chosenParts = new int[6];

		private int ChoosePart(int from, int to)
		{
			int part = Enumerable.Range(from, to - from + 1).MinBy(i => PartsOf(i) - ShipPlan[i]);
			this.chosenParts[part]++;
			return part;
		}

		private int PartsOf(int part) => (this.turn.Civ.Spaceship.Parts.Length > part ? this.turn.Civ.Spaceship.Parts[part] : 0) + this.chosenParts[part];

		private int Missing(int from, int to) => Enumerable.Range(from, to - from + 1).Sum(i => Math.Max(0, ShipPlan[i] - PartsOf(i)));

		private double ShipPartWorth(CityState city, string name)
		{
			int[] parts = this.turn.Civ.Spaceship.Parts;

			if (this.turn.Civ.Spaceship.Launched || parts.Length < 6)
				return 0;

			int building(string part) => this.turn.Cities.Count(c => c.Index != city.Index && c.Building.Improvement == ImprovementID(part));

			return name switch
			{
				"ssstructural" => city.Shields < 2 ? 0 : building("SS Structural") <= Missing(0, 0) - 1 ? 300 : 0,
				"sscomponent" => city.Shields < 3 ? 0 : building("SS Component") <= Missing(1, 2) - 1 ? 1100 : 0,
				_ => city.Shields < 3 ? 0 : building("SS Module") <= Missing(3, 5) - 1 ? 3000 : 0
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

			if (wanted == Democracy && now != Democracy)
				this.democracySince = this.turn.Number;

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

		// experiment: M = Monarchy while there is something to steal, R = Republic without treaties
		private static readonly string Tactic = Environment.GetEnvironmentVariable("STRAT") ?? "D";

		private bool diplomatTime = false;
		private List<(int City, string Role)> targets = new();

		private int Wanted() => Conquering ? Knows("Monarchy") ? Monarchy : Despotism : (this.target >= 0 || (Tactic == "D" && (this.neighbours || (Rushing && this.turn.Number - this.neighboursOn < WarGovernment)))) && Tactic == "D" && this.turn.Number < WarUntil ? Despotism : Tactic == "W" ? Knows("Monarchy") ? Monarchy : Despotism :
			Tactic == "M" && this.diplomatTime && Knows("Monarchy") ? Monarchy :
			UseDemocracy && Knows("Democracy") && this.target < 0 ? Democracy : this.turn.Civ.Government == Democracy && this.turn.Number - this.democracySince < 30 ? Democracy : Knows("The Republic") ? Republic : Knows("Monarchy") ? Monarchy : Despotism;

		/// <summary>Everything a spaceship needs is known</summary>
		private static readonly int DirectLeft = int.Parse(Environment.GetEnvironmentVariable("DIL") ?? "0");
		private static readonly int HoardFrom = int.Parse(Environment.GetEnvironmentVariable("HOA") ?? "6");
		private static readonly bool Sells = Environment.GetEnvironmentVariable("SEL") != "0";
		private static readonly int LaunchFrom = int.Parse(Environment.GetEnvironmentVariable("LAU") ?? "60");
		private static readonly int CapitalGuards = int.Parse(Environment.GetEnvironmentVariable("CAG") ?? "2");

		/// <summary>The advances still missing for a spaceship</summary>
		private HashSet<int> MissingForShip()
		{
			HashSet<int> missing = new();

			void Add(int id)
			{
				if (id < 0 || this.known.Contains(id) || !missing.Add(id))
					return;

				foreach (int needed in this.hello.Advances.First(a => a.Id == id).Requires)
					Add(needed);
			}

			foreach (string name in new[] { "Space Flight", "Plastics", "Robotics" })
				Add(this.advances.GetValueOrDefault(Key(name), -1));

			return missing;
		}

		private int AdvancesToShip() => MissingForShip().Count;

		// the shields wait for the ship
		private bool Hoarding => !ShipTime && this.turn.Number > 150 && AdvancesToShip() <= HoardFrom;

		// what a civilization in its last great work can do without, the least useful first
		private static readonly string[] ForSale = ["University", "Library", "Barracks", "Granary", "Bank", "MarketPlace", "Mass Transit", "Courthouse", "Aqueduct"];

		/// <summary>Sells what the ship no longer needs: a city can sell one improvement a turn.</summary>
		private void SellForShip()
		{
			if (!Sells || !ShipTime || this.turn.Civ.Spaceship.Launched || this.turn.Civ.Gold > 5000)
				return;

			foreach (CityState city in this.turn.Cities.ToArray())
			{
				string? sold = ForSale.FirstOrDefault(name => HasImprovement(city, name));

				if (sold != null)
					Do(new BotAction { Action = "sell", City = city.Index, Improvement = ImprovementID(sold) });
			}
		}

		private bool ShipTime => Knows("Space Flight") && Knows("Plastics") && Knows("Robotics");

		private int Upkeep() => this.turn.Cities.Sum(c => c.Improvements.Sum(i => this.hello.Improvements.First(x => x.Id == i).Upkeep));

		private static int Give => int.Parse(Environment.GetEnvironmentVariable("GIV") ?? "1");
		private static bool UseDemocracy => Environment.GetEnvironmentVariable("DEM") == "1";
		private int democracySince = -99;
		private static readonly int WarUntil = int.Parse(Environment.GetEnvironmentVariable("WUN") ?? "400");
		private static readonly int ScoutsWanted = int.Parse(Environment.GetEnvironmentVariable("SCO") ?? "1");
		private static readonly int HutPull = int.Parse(Environment.GetEnvironmentVariable("HUT") ?? "12");
		private static readonly int ScoutsFrom = int.Parse(Environment.GetEnvironmentVariable("SCF") ?? "0");
		private static readonly int ScoutsUntil = int.Parse(Environment.GetEnvironmentVariable("SCL") ?? "80");
		private int Scouts => this.turn.Number >= ScoutsFrom && this.turn.Number < ScoutsUntil ? ScoutsWanted : 1;
		private static readonly int GuardsFrom = int.Parse(Environment.GetEnvironmentVariable("GUA") ?? "12");
		private static readonly int DiplomatsFrom = int.Parse(Environment.GetEnvironmentVariable("DIP") ?? "40");
		private static readonly int EarlyFood = int.Parse(Environment.GetEnvironmentVariable("SUR") ?? "2");
		private static readonly double EarlyShields = double.Parse(Environment.GetEnvironmentVariable("SHI") ?? "4.5");
		private static readonly int Investing = int.Parse(Environment.GetEnvironmentVariable("INVT") ?? "250");
		private static readonly double InvestShare = double.Parse(Environment.GetEnvironmentVariable("INVS") ?? "0.3");


		private static readonly double ConquestTax = double.Parse(Environment.GetEnvironmentVariable("CTX") ?? "0.5");
		private static readonly double EarlyTax = double.Parse(Environment.GetEnvironmentVariable("ETX") ?? "1");
		private static readonly int EarlyTaxUntil = int.Parse(Environment.GetEnvironmentVariable("ETT") ?? "85");
		private static readonly bool CheapUnits = Environment.GetEnvironmentVariable("CHU") != "0";

		private static readonly int CheapFrom = int.Parse(Environment.GetEnvironmentVariable("SCB") ?? "999");
		private static readonly int CheapGold = int.Parse(Environment.GetEnvironmentVariable("SCG") ?? "20");
		private static readonly double LaterTax = double.Parse(Environment.GetEnvironmentVariable("LTX") ?? "0");

		private int luxury = 0, luxuryTurn = 0;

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

			// what gold buys early pays back many times
			if ((civ.Government >= Republic && this.turn.Number < Investing) || (Conquering && civ.Government == Monarchy))
				wantedIncome = Math.Max(wantedIncome, trade * (Conquering ? ConquestTax : InvestShare));

			// (settlers bought in the first centuries found cities that grow for the rest of the game)
			if (civ.Government < Republic && this.turn.Number < EarlyTaxUntil)
				wantedIncome = Math.Max(wantedIncome, trade * EarlyTax);

			if (this.turn.Cities.Exists(c => c.Index == this.palaceCity && Builds(c, "Palace")))
				wantedIncome = Math.Max(wantedIncome, trade * 0.8);

			if (this.turn.Number is > 165 and < 300 && this.turn.Cities.Exists(Unready))
				wantedIncome = Math.Max(wantedIncome, trade * MobilizeTax);

			// rivals' cities are cheaper than settlers of one's own
			if (SavingFor() is > 0 and int price && civ.Gold < price * 1.2)
				wantedIncome = Math.Max(wantedIncome, trade * 0.6);

			// (an advance costs three times as much from the birth of Christ on: until then all for science, the gold comes later)
			if (this.turn.Number >= CheapFrom && this.turn.Number < 199)
				wantedIncome = upkeep + (civ.Gold < CheapGold ? trade * 0.1 : 0);
			else if (this.turn.Number is >= 199 and < 300)
				wantedIncome = Math.Max(wantedIncome, trade * LaterTax);

			// (chariots before anything else)
			if (Rushing && (WheelFirst || (WheelSoon && this.neighbours && this.turn.Cities.Count >= SoonCities)) && this.turn.Number < 100 && !Knows("The Wheel"))
				wantedIncome = 0;

			// all that is still needed can be bought
			if (ShipTime && !civ.Spaceship.Launched)
				wantedIncome = trade;

			int citizens = this.turn.Cities.Sum(c => c.Size), idle = this.turn.Cities.Sum(c => c.Specialists);

			// (up at once, down only after a while without entertainers: otherwise it swings and cities riot)
			if (idle * 7 > citizens && this.luxury < LuxuryCap && this.turn.Number - this.luxuryTurn >= 3)
				(this.luxury, this.luxuryTurn) = (this.luxury + 1, this.turn.Number);
			else if (idle * 25 < citizens && this.luxury > 0 && this.turn.Number - this.luxuryTurn >= 12)
				(this.luxury, this.luxuryTurn) = (this.luxury - 1, this.turn.Number);

			int luxury = this.festival ? civ.MaxRate : this.luxury;
			int tax = Math.Clamp((int)Math.Ceiling(wantedIncome / trade * 10), 0, civ.MaxRate);

			if (civ.Gold < 20 && upkeep > 0)
				tax = Math.Min(civ.MaxRate, tax + 2);

			tax = Math.Min(tax, 10 - luxury);
			int science = Math.Min(civ.MaxRate, 10 - luxury - tax);
			tax = Math.Min(civ.MaxRate, 10 - luxury - science);

			// small cities lose what doesn't divide: all of their trade for gold, then all of it for science
			if (OneAtATime && luxury == 0 && this.turn.Cities.Sum(c => c.Trade) < this.turn.Cities.Count * SmallTrade && civ.MaxRate == 10 && tax > 0 && science > 0)
			{
this.collecting = civ.Gold < upkeep + 5 || this.turn.Number % 3 == 0;
				(tax, science) = this.collecting ? (10, 0) : (0, 10);
			}

			if (tax != civ.Tax || science != civ.Science)
				Do(new BotAction { Action = "rates", Tax = tax, Science = science });
		}

		private static readonly bool OneAtATime = Environment.GetEnvironmentVariable("ONE") != "0";
		private static readonly double SmallTrade = double.Parse(Environment.GetEnvironmentVariable("SMT") ?? "6");
		private bool collecting = false;

		private static readonly bool Pays = Environment.GetEnvironmentVariable("PAY") != "0";

		/// <summary>Spends the gold above the reserve on what is most urgent.</summary>
		private void Purchase(CityState city)
		{
			int gold = this.turn.Civ.Gold;
			Result result = Do(new BotAction { Action = "buy", City = city.Index });

			if (ShipTime)
				Log?.Invoke($"bought in {city.Name}: {(result.City?.Building.UnitType is int u ? this.hello.UnitTypes[u].Name : this.hello.Improvements.FirstOrDefault(i => i.Id == result.City?.Building.Improvement)?.Name)} for {gold - this.turn.Civ.Gold}, {this.turn.Civ.Gold} left");
		}

		private CityState? Find2(int city) => this.turn.Cities.Find(c => c.Index == city);

		private void Buy()
		{
			int reserve = Math.Min(Upkeep() * 2, 100) + SavingFor();

			if (ShipTime && this.turn.Number % 5 == 0)
				Log?.Invoke($"ship money: gold {this.turn.Civ.Gold} trade {this.turn.Cities.Sum(c => c.Trade)} shields {this.turn.Cities.Sum(c => c.Shields)} upkeep {Upkeep()} tax {this.turn.Civ.Tax} science {this.turn.Civ.Science} riots {this.turn.Cities.Count(c => c.Disorder)} idle {this.turn.Cities.Sum(c => c.Specialists)}; parts {string.Join("/", this.turn.Civ.Spaceship.Parts)}; work {string.Join(", ", this.shipWork.Select(w => this.hello.Improvements.First(i => i.Id == w.Value).Name + " " + (Find2(w.Key)?.ShieldBox ?? -1) + "+" + (Find2(w.Key)?.Shields ?? 0)))}");

			// (nothing is worth as much as a capital)
			if (this.turn.Cities.Find(c => c.Index == this.palaceCity && Builds(c, "Palace")) is CityState seat && seat.ShieldBox > 0 && seat.BuyCost > this.turn.Civ.Gold)
				reserve = 9999;

			foreach (CityState city in this.turn.Cities.OrderBy(BuyRank).ToArray())
			{
				if (EarlyApollo && city.Building.Improvement is int part && IsShipWork(part) && !this.shipWork.ContainsKey(city.Index))
					continue;

				if (city.Building.UnitType is int unit && this.hello.UnitTypes[unit].Role is not (6 or 7) && !Supports(city))
					continue;

				// the settlers of a city of one citizen are its end
				if (city.Size < 2 && city.Building.UnitType is int last && this.hello.UnitTypes[last].Role == 5)
					continue;

				bool isGuard = city.Building.UnitType is int g && this.hello.UnitTypes[g] is { Domain: 0, Role: 1 };
				bool empty = isGuard && this.turn.Number > 40 && !this.turn.Units.Exists(u => IsGuard(u) && Place(u) == Place(city));
				bool urgent = empty || (isGuard && (this.danger[Place(city)] > 0 || Unready(city)) && Garrison(Place(city)) < WantedGuards(city));
				int available = this.turn.Civ.Gold - (urgent || Builds(city, "Palace") ? 0 : reserve);
				int cost = city.Building.UnitType is int u ? this.hello.UnitTypes[u].Cost :
					this.hello.Improvements.First(i => i.Id == city.Building.Improvement).Cost;
				int left = cost - city.ShieldBox;

				bool dearly = city.Building.Improvement is int thing && IsDear(thing);

				// a unit costs more than a building of as many shields, and the city can change its mind
				if (CheapUnits && city.Building.UnitType is int wantedUnit && !city.Disorder && left > city.Shields && (city.ShieldBox > 0 || urgent))
				{
					Improvement? plain = city.CanBuild.Improvements.Where(i => !IsDear(i)).Select(i => this.hello.Improvements.First(x => x.Id == i))
						.Where(i => i.Cost >= cost && i.Cost <= cost + 20).MinBy(i => i.Cost);
					int price = plain == null ? int.MaxValue : (plain.Cost - city.ShieldBox) * (city.ShieldBox == 0 ? 4 : 2);

					if (plain != null && price < city.BuyCost && price <= available)
					{
						Result start = Do(new BotAction { Action = "build", City = city.Index, Improvement = plain.Id });

						if (start.City != null && start.City.BuyCost > 0 && start.City.BuyCost <= available && start.City.BuyCost < city.BuyCost)
							Purchase(city);

						Do(new BotAction { Action = "build", City = city.Index, UnitType = wantedUnit });
						continue;
					}
				}

				if (city.Disorder || city.BuyCost <= 0 || (!dearly && city.BuyCost > available) || left <= city.Shields || (city.ShieldBox == 0 && !urgent && !NeedsTemple(city)))
					continue;

				// everything for the ship
				if (ShipTime && !this.turn.Civ.Spaceship.Launched && !urgent && !(dearly && IsShipWork(city.Building.Improvement!.Value)) && !(EarlyApollo && city.Building.UnitType is int carrier && this.hello.UnitTypes[carrier].Role == 7))
					continue;

				if (city.Building.Improvement is int dear && IsDear(dear))
				{
					if (dear == ImprovementID("Apollo Program") || !this.hello.Improvements.First(i => i.Id == dear).Wonder)
						BuyDear(city, dear, available);

					continue;
				}

				bool wonder = city.Building.Improvement is int id && this.hello.Improvements.First(i => i.Id == id).Wonder;

				if (urgent || !wonder || city.Building.Improvement == ImprovementID("Apollo Program"))
					Purchase(city);
			}
		}

		private static readonly bool EarlyApollo = Environment.GetEnvironmentVariable("APO") != "0";
		private static readonly int PeaceFrom = int.Parse(Environment.GetEnvironmentVariable("PEA") ?? "999");

		// what each city does for the ship, by city, planned once a turn
		private readonly Dictionary<int, int> shipWork = new();

		/// <summary>The Apollo Program, then the parts still missing, the dearest first, for the cities with the most shields.</summary>
		private void PlanShip()
		{
			this.shipWork.Clear();

			if (!(ShipTime || (EarlyApollo && Knows("Space Flight"))) || this.turn.Civ.Spaceship.Launched)
				return;

			CityState[] cities = this.turn.Cities.Where(c => c.ShieldBox > 0 || c.Shields > 0)
				.OrderByDescending(c => c.ShieldBox + c.Shields * 8 + (c.Building.Improvement is int id && IsShipWork(id) ? 40 : 0)).ToArray();
			int apollo = ImprovementID("Apollo Program");

			if (cities.FirstOrDefault(c => c.CanBuild.Improvements.Contains(apollo)) is CityState builder)
			{
				this.shipWork[builder.Index] = apollo;
				this.wonderCity = builder.Index;
			}

			if (!ShipTime)
				return;

			foreach ((string name, int from, int to) in new[] { ("SS Module", 3, 5), ("SS Component", 1, 2), ("SS Structural", 0, 0) })
			{
				int id = ImprovementID(name);

				foreach (CityState city in cities.Where(c => !this.shipWork.ContainsKey(c.Index) && c.CanBuild.Improvements.Contains(id)).Take(Missing(from, to)).ToArray())
					this.shipWork[city.Index] = id;
			}
		}

		private bool IsShipWork(int id) => id == ImprovementID("Apollo Program") || id == ImprovementID("SS Structural") || id == ImprovementID("SS Component") || id == ImprovementID("SS Module");

		/// <summary>Wonders and ship parts cost twice as much gold as other improvements</summary>
		private bool IsDear(int id)
		{
			Improvement improvement = this.hello.Improvements.First(i => i.Id == id);
			return improvement.Wonder || Key(improvement.Name) is "ssstructural" or "sscomponent" or "ssmodule";
		}

		/// <summary>
		/// Buys a plain improvement and goes on with the wonder or ship part: a city keeps its shields when it builds something else,
		/// and plain improvements cost half as much.
		/// </summary>
		private void BuyDear(CityState city, int wanted, int available)
		{
			int needed = this.hello.Improvements.First(i => i.Id == wanted).Cost;
			Improvement[] plain = city.CanBuild.Improvements.Where(i => !IsDear(i)).Select(id => this.hello.Improvements.First(i => i.Id == id))
				.Where(i => i.Cost > city.ShieldBox && 2 * (i.Cost - city.ShieldBox) <= available).ToArray();
			Improvement? first = plain.Where(i => i.Cost >= needed).MinBy(i => i.Cost) ?? plain.MaxBy(i => i.Cost);

			if (first == null)
			{
				if (city.BuyCost <= available)
					Purchase(city);

				return;
			}

			Result start = Do(new BotAction { Action = "build", City = city.Index, Improvement = first.Id });

			if (start.City != null && start.City.BuyCost > 0 && start.City.BuyCost <= available)
				Purchase(city);

			Do(new BotAction { Action = "build", City = city.Index, Improvement = wanted });
		}

		/// <summary>The price of a rival's city that a diplomat stands ready to buy</summary>
		private int SavingFor()
		{
			if (ShipTime || !this.turn.Units.Exists(u => TypeOf(u).Role == 6))
				return 0;

			int[] known = this.turn.SeenCities.Where(c => this.prices.ContainsKey(this.world.At(c.X, c.Y)))
				.Select(c => this.prices[this.world.At(c.X, c.Y)].Price * (AtPeace(c.Owner) ? 2 : 1)).Where(p => p <= 1200).ToArray();

			return known.Length > 0 ? known.Min() : 0;
		}

		private double BuyRank(CityState city)
		{
			bool guard = city.Building.UnitType is int u && this.hello.UnitTypes[u].Role == 1;
			bool settlers = city.Building.UnitType is int s && this.hello.UnitTypes[s].Role == 5;

			bool ship = city.Building.Improvement is int part && (part == ImprovementID("Apollo Program") || part == ImprovementID("SS Structural") ||
				part == ImprovementID("SS Component") || part == ImprovementID("SS Module"));
			bool attacker = AllIn && Fighting && city.Building.UnitType is int a && this.hello.UnitTypes[a] is { Domain: 0, Role: 0, Attack: >= 4 };
			bool boat = Colonies && city.Building.UnitType is int b && this.hello.UnitTypes[b] is { Domain: 2, Hold: > 0 };

			if (Builds(city, "Palace"))
				return -200;

			return (guard && Garrison(Place(city)) == 0 ? -100 : this.danger[Place(city)] > 0 && guard ? 0 : ship ? 50 : attacker ? 55 : Raiders > 0 && city.Building.UnitType is int d && this.hello.UnitTypes[d].Role == 6 ? 58 : boat ? 60 : settlers ? 100 : guard ? 200 : 300) + city.BuyCost * 0.2;
		}

		private void Spaceship()
		{
			Spaceship ship = this.turn.Civ.Spaceship;

			if (!ship.Exists || ship.Launched || ship.Parts.Length < 6)
				return;

			bool complete = Enumerable.Range(1, 5).All(i => ship.Parts[i] >= ShipPlan[i]) && ship.Parts[0] >= ShipPlan[0];

			if (complete || (ship.Chance >= LaunchFrom && ship.Parts.Skip(1).All(p => p > 0)))
				Do(new BotAction { Action = "spaceship" });
		}

		#endregion

		#region Questions

		public int Answer(Question question)
		{
			// (a leader who has just been met has nothing more to say for a while)
			if (Statecraft && question.Civ is int speaker)
				this.spokeOn[speaker] = this.turn.Number;

			switch (question.Ask)
			{
				// (a treaty would stop the attack, and the senate signs every one)
				case "audience": return question.WithRole(IsEnemy(question.Civ) ? "dismiss" : "grant");
				// (the leader asks only for what is there, and who is not paid ends the treaty)
				case "tribute": return question.WithRole(Pays || (question.Gold ?? 0) <= this.turn.Civ.Gold ? "pay" : "refuse");
				case "diplomat_action": return AnswerDiplomat(question);
				case "incite": return AnswerIncite(question);
				case "peace" when Statecraft: return question.WithRole(question.Civ is int asks && Winning(asks) ? "refuse" : "accept");
				case "peace" when IsEnemy(question.Civ): return question.WithRole("refuse");
				case "demand_advance" when IsEnemy(question.Civ): return question.WithRole("refuse");
				case "peace": case "ceasefire_for_advance": case "peace_for_gold": case "surrender":
					return question.WithRole("accept");
				case "demand_advance": return question.WithRole(Give >= 1 ? "give" : "refuse");
				case "exchange_advances" when Give == 2 && this.turn.Number > 200: return question.WithRole("refuse");
				case "exchange_advances": return question.WithRole("accept");
				case "cancel_treaty": return question.WithRole("refuse");
				case "war_for_gold": return question.WithRole("refuse");
				case "break_peace" when (this.missionCity >= 0 || this.marching.Count > 0) && this.turn.Civ.Government < Republic: return question.WithRole("break");
				case "break_peace": case "weak_attack": case "bribe": return question.WithRole("cancel");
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
				case "spaceship_component": return question.WithRole(ChoosePart(1, 2) == 1 ? "propulsion" : "fuel");
				case "spaceship_module": return question.WithRole(ChoosePart(3, 5) switch { 3 => "habitation", 4 => "life_support", _ => "solar" });
				default: return question.Default;
			}
		}

		private static readonly bool RepublicFirst = Environment.GetEnvironmentVariable("REP") == "1";

		private int ChooseAdvance(Question question)
		{
			IEnumerable<string> plan = Colonies && Tactic == "D" ? (Rushing && this.neighbours ? RushPlan : []).Concat(ColonyPlan).Concat(this.neighbours ? WarPlan : []).Concat(ResearchPlan) : Tactic == "C" ? ConquestPlan.Concat(ResearchPlan) : Tactic is "W" or "D" && this.neighbours ? WarPlan.Concat(ResearchPlan) : this.neighbours && WarFrom < 600 ? ResearchPlan.Take(9).Concat(WarPlan).Concat(ResearchPlan) : Tactic == "M" ? ResearchPlan.Take(4).Append("Monarchy").Concat(ResearchPlan) : ResearchPlan;

			if (RepublicFirst || (OneAtATime && this.turn.Number >= 60 && this.turn.Cities.Sum(c => c.Trade) < 1.3 * this.turn.Cities.Sum(c => c.Size)))
				plan = (this.neighbours ? new[] { "Alphabet", "Bronze Working", "Code of Laws", "Writing", "Literacy", "The Republic" } : ["Alphabet", "Code of Laws", "Writing", "Literacy", "The Republic"]).Concat(plan);

			if (GreatWorks && Knows("The Republic") && this.turn.Cities.Count >= GreatWorkCities)
				plan = GreatWorkPlan.Concat(plan);

			if (Rushing && (WheelFirst || this.neighbours))
				plan = RushPlan.Concat(plan);

			if (SeaWar && Rushing && !this.neighbours && this.turn.Number >= SeaPlanFrom)
				plan = SeaPlan.Concat(plan);

			foreach (string goal in Direct && (this.known.Count >= DirectFrom || AdvancesToShip() <= DirectLeft) ? ShipPlanAdvances.Concat(plan) : plan)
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
