using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenCiv1.Bots.Protocol
{
	/// <summary>The strategist's ships: they find other lands, and take diplomats and settlers there.</summary>
	public partial class Strategist
	{
		// the city the ships use, by square; and the units that go overseas
		private int port = -1;
		private readonly HashSet<int> seaBound = new();
		private readonly HashSet<int> badLandings = new();

		// what lies overseas: a square, the sea square beside it, what to do there and how much that is worth
		private List<(int At, int Beside, string Role, double Value)> overseas = new();
		private bool seaFrontier = false;

		private bool IsSea(int at) => this.world.Terrain[at] == World.Ocean;

		private bool IsCoast(int at) => this.world.Near[at].Any(this.world.IsLand);

		/// <summary>A Trireme can cross here and be beside land again the same turn.</summary>
		private bool NearCoast(int at) => IsCoast(at) || this.world.Near[at].Any(IsCoast);

		private bool IsPort(int at) => this.world.Near[at].Any(n => IsSea(n) && this.world.RegionSize[this.world.Region[n]] > 25);

		private bool IsShip(UnitState unit) => TypeOf(unit) is { Domain: 2, Hold: > 0 };

		private Dictionary<int, (int Cost, int From)> SeaWays(int from, bool coastal, int limit = 240) =>
			this.world.Walk(from, limit, s => !IsOwnCity(s) && (IsForeign(s) || (coastal && !NearCoast(s))), true, IsOwnCity);

		/// <summary>Looks, now and then, at what ships could do.</summary>
		private void PlanFleet()
		{
			if (this.turn.Cities.Count == 0)
				return;

			CityState? now = this.turn.Cities.Find(c => Place(c) == this.port);

			// (the port stays where an army waits for its ships)
			if (now == null || (this.turn.Number % 40 == 0 && !ArmyWaits))
			{
				this.port = this.turn.Cities.Where(c => IsPort(Place(c))).OrderByDescending(c => c.Shields * 2 + c.Size + (c == now ? 4 : 0)).Select(Place).FirstOrDefault(-1);
			}

			this.overseas.Clear();
			this.seaFrontier = false;

			if (this.port < 0)
				return;

			bool coastal = !(Knows("Navigation") || Knows("Magnetism"));
			var ways = SeaWays(this.port, coastal);
			HashSet<int> ownRegions = this.turn.Cities.Select(c => this.world.Region[Place(c)]).ToHashSet();
			HashSet<int> close = new();

			foreach (int city in this.turn.Cities.Select(Place).Concat(this.turn.SeenCities.Select(c => this.world.At(c.X, c.Y))))
				foreach ((int square, int _) in this.world.Around(city, CitySpace - 1))
					close.Add(square);

			Dictionary<int, SeenCity> rivals = this.turn.SeenCities.Where(c => c.Owner != 0).ToDictionary(c => this.world.At(c.X, c.Y));
			Dictionary<int, (int At, int Beside, string Role, double Value)> best = new();

			foreach ((int sea, (int cost, int _)) in ways)
			{
				if (!IsSea(sea))
					continue;

				foreach (int land in this.world.Near[sea])
				{
					if (this.world.Terrain[land] < 0)
					{
						this.seaFrontier = true;
						continue;
					}

					if (!this.world.IsLand(land) || this.badLandings.Contains(land))
						continue;

					string role;
					double value;

					// (nobody enters a foreign city from a ship: a diplomat lands beside it and walks in)
					if (rivals.ContainsKey(land))
						continue;

					// (two squares away, out of the garrison's reach; its two moves take it there in the next turn)
					foreach ((int city, bool near) in this.world.Near[land].Where(rivals.ContainsKey).Select(c => (c, true)).Concat(this.world.Near[land]
						.Where(n => this.world.IsLand(n) && !rivals.ContainsKey(n) && !IsForeignUnit(n, true) && this.hello.Terrain[Math.Min(this.world.Terrain[n], 11)].MoveCost <= 1)
						.SelectMany(n => this.world.Near[n].Where(rivals.ContainsKey)).Where(c => !this.world.Near[land].Contains(c)).Distinct().Select(c => (c, false))).ToArray())
					{
						SeenCity rival = rivals[city];
						role = Mission(rival.Owner, city, rival.Size);
						value = role switch { "sue" => 150, "steal" => 100, "incite" => 70, "meet" => Envoys ? 130 : 50, _ => 0 } - cost / 6.0 - (near && !AtPeace(rival.Owner) ? 30 : 0);

						if (role != "" && value > 0 && !IsForeignUnit(land, true) && (!best.TryGetValue(city, out var other) || other.Value < value))
							best[city] = (land, sea, role, value);
					}

					if (this.world.Near[land].Any(rivals.ContainsKey))
						continue;
					{
						// (near one's own land walking is simpler)
						if (close.Contains(land) || this.badSites.Contains(land) || ownRegions.Contains(this.world.Region[land]) || IsForeign(land) || this.world.Place(land)[1] is < 2 or > 47)
							continue;

						role = "settle";
						value = this.world.SiteValue(land, this.use) - cost / 6.0;

						if (value < 25)
							continue;
					}

					if (role != "" && value > 0 && (!best.TryGetValue(land, out var known) || known.Value < value))
						best[land] = (land, sea, role, value);
				}
			}

			this.overseas = best.Values.OrderByDescending(o => o.Value).ToList();

			if (this.turn.Number % 20 == 0)
				Log?.Invoke($"fleet: port {string.Join(',', this.world.Place(this.port))} ships {Ships} waiting {this.seaBound.Count} sea {ways.Count} overseas {string.Join(' ', this.overseas.GroupBy(o => o.Role).Select(g => $"{g.Key}:{g.Count()}"))} frontier {this.seaFrontier} land targets {this.targets.Count} rival cities {rivals.Count}");
		}

		/// <summary>Ships built here can sail to the port.</summary>
		private bool SharesSea(int at) => this.port >= 0 && IsPort(at) &&
			this.world.Near[at].Where(IsSea).Select(s => this.world.Region[s]).Intersect(this.world.Near[this.port].Where(IsSea).Select(s => this.world.Region[s])).Any();

		private int Ships => this.turn.Units.Count(IsShip);

		private int SeaBound(int role) => this.turn.Units.Count(u => this.seaBound.Contains(u.Id) && TypeOf(u).Role == role);

		/// <summary>What the port builds for the ships.</summary>
		private int? ForTheFleet(CityState city, UnitType[] units)
		{
			if (city.Shields < 2 || (Place(city) != this.port && !(Colonies && SharesSea(Place(city)))))
				return null;

			int building = this.turn.Cities.Count(c => c.Index != city.Index && c.Building.UnitType is int t && this.hello.UnitTypes[t] is { Domain: 2, Hold: > 0 });
			UnitType? ship = units.Where(u => u is { Domain: 2, Hold: > 0 }).OrderBy(u => u.Cost - u.Move * 3).FirstOrDefault();
			UnitType? diplomat = units.FirstOrDefault(u => u.Role == 6), settlers = units.FirstOrDefault(u => u.Role == 5);
			int thefts = this.overseas.Count(o => o.Role is not ("settle" or "meet")), sites = this.overseas.Count(o => o.Role == "settle");

			// (one envoy a ship can meet them all)
			bool meetings = this.overseas.Exists(o => o.Role == "meet");
			thefts += !meetings ? 0 : Envoys ? Math.Max(0, Math.Min(1, Ships) - thefts) : this.overseas.Count(o => o.Role == "meet");

			if (ship != null && Ships + building < (Colonies && sites >= 8 ? 2 + this.turn.Cities.Count / 8 : thefts + sites > 0 ? 1 + this.turn.Cities.Count / 10 : this.seaFrontier && this.turn.Cities.Count >= 3 ? (Tactic == "C" || Colonies) && this.turn.Cities.Count >= 6 ? 2 : 1 : 0))
				return ship.Id;

			if (Ships == 0 || Place(city) != this.port)
				return null;

			if (settlers != null && city.Size >= 3 && sites > SeaBound(5) && SeaBound(5) < Ships && this.turn.Number < 400)
				return settlers.Id;

			if (diplomat != null && thefts > SeaBound(6) && SeaBound(6) < Ships * 3)
				return diplomat.Id;

			return null;
		}

		/// <summary>Takes a unit that has nothing to do on this land to the port. True when it goes or waits there.</summary>
		private bool GoOverseas(UnitState unit)
		{
			int role = TypeOf(unit).Role, at = Place(unit);

			if (!this.seaBound.Contains(unit.Id))
			{
				int places = this.overseas.Count(o => (o.Role == "settle") == (role == 5));

				if (this.port < 0 || places <= SeaBound(role) || Ships == 0 || (role == 5 && (Colonies ? SeaBound(5) >= Ships * 3 : at != this.port || SeaBound(5) >= Ships)))
					return false;

				this.seaBound.Add(unit.Id);
			}

			// (its ship spends the night in a city on the way)
			if (at != this.port && this.turn.Units.Exists(u => IsShip(u) && Place(u) == at))
			{
				if (unit.Orders != 3)
					Order(unit, "sentry");

				return true;
			}

			if (at != this.port)
			{
				if (!this.world.Walk(at, 200, s => Blocked(s, false)).ContainsKey(this.port))
				{
					this.seaBound.Remove(unit.Id);
					return false;
				}

				Travel(unit, this.port, false);
			}

			if (Find(unit.Index) is UnitState here && Place(here) == this.port && here.Orders != 3)
				Order(here, "sentry");

			return true;
		}

		private readonly Dictionary<int, int> waitedSince = new();

		// one ship looks for the rivals' lands: nobody can be attacked, robbed or traded with before he is found
		private static readonly bool ScoutShips = Environment.GetEnvironmentVariable("SCS") != "0";
		private int scoutShip = -1;
		private static readonly int ShipScoutUntil = int.Parse(Environment.GetEnvironmentVariable("SSU") ?? "600");
		private static readonly int CoastBonus = int.Parse(Environment.GetEnvironmentVariable("COB") ?? "100");

		private bool IsScoutShip(UnitState ship)
		{
			if (!ScoutShips || this.turn.Number >= ShipScoutUntil)
				return false;

			// (one that waits for passengers leaves the search to the next)
			if (!this.turn.Units.Exists(u => u.Id == this.scoutShip && !this.turn.Units.Exists(p => Place(p) == Place(u) && this.seaBound.Contains(p.Id))))
				this.scoutShip = ship.Id;

			return ship.Id == this.scoutShip;
		}

		private void MoveShip(UnitState unit)
		{
			int index = unit.Index;
			bool coastal = TypeOf(unit).Name == "Trireme";

			for (int i = 0; i < 12 && Find(index) is UnitState ship; i++)
			{
				int at = Place(ship);
				UnitState[] aboard = this.turn.Units.Where(u => Place(u) == at && this.seaBound.Contains(u.Id)).ToArray();

				if (IsSea(at) && (Land(aboard.Where(u => !IsWarCargo(u)).ToArray(), at) || LandSoldiers(aboard, at)))
					continue;

				if (ship.MovesLeft <= 0)
					return;

				// (the settlers take the next one)
				if (ArmyWaits && at == this.port && TypeOf(ship).Hold >= 3 && !aboard.Any(IsWarCargo) && ship.Id != this.scoutShip)
					return;

				if (at == this.port && aboard.Length > 0 && aboard.Length < Math.Min(TypeOf(ship).Hold, 2) && aboard.All(u => TypeOf(u).Role == 6) &&
					!(Envoys && this.overseas.Exists(o => o.Role == "meet")))
				{
					// one diplomat waits for another for a while
					if (this.turn.Number - this.waitedSince.GetValueOrDefault(ship.Id, -99) > 30)
						this.waitedSince[ship.Id] = this.turn.Number;

					if (this.turn.Number - this.waitedSince[ship.Id] < 10)
						return;
				}

				var ways = SeaWays(at, coastal);
				int goal = -1;

				if (aboard.Length == 0 && IsScoutShip(ship))
				{
					// (along foreign coasts: cities lie there)
					HashSet<int> home = this.turn.Cities.Select(c => this.world.Region[Place(c)]).ToHashSet();
					goal = ways.Where(w => w.Key != at && this.world.Near[w.Key].Any(n => this.world.Terrain[n] < 0))
						.OrderBy(w => w.Value.Cost - (this.world.Near[w.Key].Any(n => this.world.IsLand(n) && !home.Contains(this.world.Region[n])) ? CoastBonus : 0)).Select(w => w.Key).FirstOrDefault(-1);

					if (goal < 0 && ship.Id == this.scoutShip)
						this.scoutShip = -1;
				}

				if (aboard.Any(IsWarCargo))
				{
					goal = this.landings.Where(l => ways.ContainsKey(l.Sea)).OrderBy(l => ways[l.Sea].Cost).Select(l => l.Sea).FirstOrDefault(-1);
				}
				else if (aboard.Length > 0)
				{
					goal = this.overseas.Where(o => aboard.Any(u => (TypeOf(u).Role == 5) == (o.Role == "settle")) && ways.ContainsKey(o.Beside))
						.OrderByDescending(o => o.Value - ways[o.Beside].Cost / 4.0).Select(o => o.Beside).FirstOrDefault(-1);
				}
				else if (goal < 0 && this.turn.Units.Any(u => this.seaBound.Contains(u.Id) && !this.turn.Units.Any(s => IsShip(s) && s.Id != ship.Id && Place(s) == Place(u))))
				{
					goal = this.port;
				}

				// (the attackers at the port need it)
				if (goal < 0 && aboard.Length == 0 && this.bySea && TypeOf(ship).Hold >= 3)
					goal = this.port;

				if (goal < 0 && (aboard.Length == 0 || (Envoys && aboard.All(u => TypeOf(u).Role == 6))))
				{
					// (the known sea beside the unknown, the nearest first)
					goal = ways.Where(w => w.Key != at && this.world.Near[w.Key].Any(n => this.world.Terrain[n] < 0)).OrderBy(w => w.Value.Cost).Select(w => w.Key).FirstOrDefault(-1);
				}

				if (goal < 0)
					goal = this.port;

				if (goal == at || !ways.ContainsKey(goal))
				{
					if (IsOwnCity(at))
						return;

					Order(ship, "sentry");
					return;
				}

				int step = World.FirstStep(ways, at, goal);

				// (a crossing starts with all its moves)
				if (coastal && IsSea(step) && !IsCoast(step) && (IsCoast(at) || !IsSea(at)) && ship.MovesLeft < TypeOf(ship).Move)
					return;

				// (in a city on the way they get up, and the ship would leave without them)
				if (!IsSea(at))
				{
					foreach (UnitState passenger in aboard.Where(u => u.Orders != 3))
						Order(passenger, "sentry");
				}

				if (!Order(ship, "move", step).Ok)
					return;

				// (the passengers came along)
				if (aboard.Length > 0 && this.turn.Units.Exists(u => u.Index == index))
				{
					Turn now = this.game.State();
					this.turn.Units = now.Units;
				}
			}
		}

		/// <summary>Sends those aboard to what lies beside the ship. True when somebody went.</summary>
		private bool Land(UnitState[] aboard, int at)
		{
			foreach (UnitState unit in aboard)
			{
				if (unit.MovesLeft <= 0)
					continue;

				bool settlers = TypeOf(unit).Role == 5;
				int to = this.overseas.Where(o => (o.Role == "settle") == settlers && this.world.Near[at].Contains(o.At) && !IsForeignUnit(o.At, settlers))
					.OrderByDescending(o => o.Value).Select(o => o.At).FirstOrDefault(-1);

				if (to < 0)
					continue;

				(this.missionCity, this.missionTries) = (to, 0);
				bool gone = Order(unit, "move", to).Ok;
				this.missionCity = -1;

				// (an envoy stays aboard)
				if (!settlers && this.turn.SeenCities.Find(c => this.world.At(c.X, c.Y) == to) is SeenCity host && this.metOn.GetValueOrDefault(host.Owner, -99) == this.turn.Number)
				{
					PlanFleet();
					return true;
				}

				if (settlers)
				{
					this.seaBound.Remove(unit.Id);

					if (gone)
						this.sites[unit.Id] = to;
				}

				if (gone && !settlers)
					this.seaBound.Remove(unit.Id);

				if (gone || settlers)
				{
					PlanFleet();
					return true;
				}

				this.badLandings.Add(to);
			}

			return false;
		}

		private bool IsForeignUnit(int at, bool matters) => matters && this.turn.SeenUnits.Exists(u => this.world.At(u.X, u.Y) == at);
	}
}
