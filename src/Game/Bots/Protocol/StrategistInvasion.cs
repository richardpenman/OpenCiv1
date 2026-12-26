using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenCiv1.Bots.Protocol
{
	/// <summary>The strategist's invasions: attackers gather at the port, cross the sea in groups and land beside a rival's city.</summary>
	public partial class Strategist
	{
		private static readonly bool Invasions = Environment.GetEnvironmentVariable("INV") != "0";
		private static readonly int InvadeFrom = int.Parse(Environment.GetEnvironmentVariable("INF") ?? "100");
		private static readonly int SeaPlanFrom = int.Parse(Environment.GetEnvironmentVariable("SPF") ?? "70");
		private static readonly int GroupSize = int.Parse(Environment.GetEnvironmentVariable("ING") ?? "3");
		private static readonly double InvasionArmy = double.Parse(Environment.GetEnvironmentVariable("INA") ?? "1.5");

		// the target lies on another land than the port; and where ships can stop: a sea square and the land beside it
		private bool bySea = false;
		private readonly List<(int Sea, int Land)> landings = new();

		private static readonly bool NoTreaties = Environment.GetEnvironmentVariable("NOT") == "1";

		/// <summary>The civilization whose city the attackers are to take</summary>
		private bool IsEnemy(int? civ) => (NoFriends && CanInvade && civ != null && !AtPeace(civ.Value)) || IsTargetOwner(civ);

		private static readonly bool NoFriends = Environment.GetEnvironmentVariable("NOF") == "1";
		private static readonly int FleetHold = int.Parse(Environment.GetEnvironmentVariable("INH") ?? "9");

		private bool IsTargetOwner(int? civ) => NoTreaties && civ != null && this.target >= 0 && Soldiers >= 3 && !AtPeace(civ.Value) &&
			this.turn.SeenCities.Exists(c => c.Owner == civ && this.world.At(c.X, c.Y) == this.target);

		private bool IsWarCargo(UnitState unit) => TypeOf(unit) is { Domain: 0, Role: 0 or 1 };

		/// <summary>Ships that can take a group across the open sea</summary>
		private bool CanInvade => Invasions && this.port >= 0 && this.turn.Number >= (Tactic == "C" ? 90 : InvadeFrom) && this.turn.Cities.Count >= 6 &&
			(Knows("Navigation") || Knows("Magnetism") || Knows("Industrialization"));

		/// <summary>The rival's city overseas that the ships reach first, when no city can be reached on foot.</summary>
		private void ChooseInvasion(int before)
		{
			if (!CanInvade)
				return;

			var ways = SeaWays(this.port, false);
			bool senate = this.turn.Civ.Government >= Republic;
			double bestValue = double.MaxValue;
			int strength = this.turn.Cities.Select(c => BestSoldier(c.CanBuild.Units.Select(u => this.hello.UnitTypes[u]))?.Attack ?? 0).Max();

			foreach (SeenCity rival in this.turn.SeenCities.Where(c => c.Owner != 0))
			{
				int at = this.world.At(rival.X, rival.Y);
				bool friend = AtPeace(rival.Owner);

				if ((friend && senate) || (this.refused.TryGetValue(at, out int no) && this.turn.Number - no < 20))
					continue;

				int cost = Stops(at, ways).Select(s => ways[s.Sea].Cost).DefaultIfEmpty(int.MaxValue).Min();

				if (cost == int.MaxValue || strength < DefenseOf(at) * 2)
					continue;

				double value = cost + (friend ? 30 : 0) - (at == before ? 25 : 0) - rival.Size + (Statecraft ? Reluctance(rival, before) : 0);

				if (value < bestValue)
					(bestValue, this.target, this.rally) = (value, at, this.port);
			}
		}

		/// <summary>The best defender seen in a city, or what its owner has elsewhere</summary>
		private int DefenseOf(int city)
		{
			int owner = this.turn.SeenCities.Find(c => this.world.At(c.X, c.Y) == city)?.Owner ?? -1;
			var inside = this.turn.SeenUnits.Where(u => this.world.At(u.X, u.Y) == city).Select(u => this.hello.UnitTypes[u.Type].Defense).ToArray();

			return inside.Length > 0 ? inside.Max() : this.turn.SeenUnits.Where(u => u.Owner == owner).Select(u => this.hello.UnitTypes[u.Type].Defense).DefaultIfEmpty(2).Max();
		}

		private IEnumerable<(int Sea, int Land)> Stops(int city, Dictionary<int, (int Cost, int From)> ways) =>
			this.world.Near[city].Where(l => this.world.IsLand(l) && !IsForeign(l) && !IsOwnCity(l) && !this.badLandings.Contains(l))
				.SelectMany(l => this.world.Near[l].Where(s => IsSea(s) && ways.ContainsKey(s)).Select(s => (s, l)));

		/// <summary>Looks where the ships can land, and sends a group aboard when it is large enough.</summary>
		private void PlanInvasion()
		{
			this.landings.Clear();
			this.bySea = this.target >= 0 && this.port >= 0 && this.world.Region[this.target] != this.world.Region[this.port];

			if (this.turn.Number % 20 == 0 && CanInvade)
				Log?.Invoke($"invasion? target {this.target} by sea {this.bySea}; rivals {string.Join(' ', this.turn.SeenCities.Where(c => c.Owner != 0).Select(c => $"{c.Owner}:{c.X},{c.Y} size {c.Size} defense {DefenseOf(this.world.At(c.X, c.Y))}{(AtPeace(c.Owner) ? " peace" : "")}"))}");

			if (!this.bySea)
				return;

			var ways = SeaWays(this.port, false);

			// into a city taken before, or beside the target
			if (this.rally != this.port && IsOwnCity(this.rally))
				this.landings.AddRange(this.world.Near[this.rally].Where(s => IsSea(s) && ways.ContainsKey(s)).Select(s => (s, this.rally)));

			if (this.landings.Count == 0)
				this.landings.AddRange(Stops(this.target, ways));

			UnitState[] ships = this.turn.Units.Where(u => IsShip(u) && Place(u) == this.port && TypeOf(u).Name != "Trireme").ToArray();
			UnitState[] soldiers = this.turn.Units.Where(u => IsSoldier(u) && Place(u) == this.port).ToArray();
			int hold = ships.Sum(s => TypeOf(s).Hold), waiting = this.turn.Units.Count(u => IsWarCargo(u) && this.seaBound.Contains(u.Id) && Place(u) == this.port);

			if (this.turn.Number % 10 == 0)
				Log?.Invoke($"invasion: target {Where(this.target)} from {Where(this.port)}, landings {this.landings.Count}, ships at the port {ships.Length} ({hold}), soldiers there {soldiers.Length} of {Soldiers}");

			UnitState[] guards = this.turn.Units.Where(u => IsGuard(u) && Place(u) == this.port).OrderByDescending(u => TypeOf(u).Defense).ToArray();

			// (attackers alone on the beach die together in the first night)
			if (this.landings.Count == 0 || hold - waiting < GroupSize + 1 || soldiers.Length < GroupSize || guards.Length < 2)
				return;

			int room = hold - waiting;
			UnitState[] defenders = guards.Take(Math.Min(guards.Length - 1, Math.Max(1, room / 4))).ToArray();
			UnitState[] group = defenders.Concat(soldiers.Where(u => !this.seaBound.Contains(u.Id)).Take(room - defenders.Length)).ToArray();

			Log?.Invoke($"invasion: {group.Length} embark for {Where(this.target)} on {ships.Length} ships");

			foreach (UnitState unit in group)
			{
				this.seaBound.Add(unit.Id);

				if (unit.Orders != 3)
					Order(unit, "sentry");
			}
		}

		/// <summary>The attackers at home go to the port. True when the soldier still has the sea before it.</summary>
		private bool MoveInvader(UnitState soldier)
		{
			int at = Place(soldier);

			if (IsSea(at) || this.seaBound.Contains(soldier.Id))
				return true;

			if (!this.bySea || this.world.Region[at] == this.world.Region[this.target])
				return false;

			if (at != this.port)
				Travel(soldier, this.port, false);
			else if (soldier.Orders is not (1 or 2))
				Order(soldier, "fortify");

			return true;
		}

		/// <summary>Puts soldiers ashore from a ship beside a landing. True when somebody went.</summary>
		private bool LandSoldiers(UnitState[] aboard, int at)
		{
			foreach (UnitState unit in aboard.Where(IsWarCargo).OrderByDescending(u => TypeOf(u).Defense))
			{
				if (unit.MovesLeft <= 0)
					continue;

				// everybody on the same square, where the ground helps the most
				int to = this.landings.Where(l => l.Sea == at && (!IsForeign(l.Land) || IsOwnCity(l.Land)))
					.OrderByDescending(l => IsOwnCity(l.Land) ? 100 : this.turn.Units.Count(u => Place(u) == l.Land) * 10 + this.hello.Terrain[Math.Min(this.world.Terrain[l.Land], 11)].Defense)
					.Select(l => l.Land).FirstOrDefault(-1);

				if (to < 0)
					return false;

				if (Order(unit, "move", to).Ok)
				{
					this.seaBound.Remove(unit.Id);

					if (!IsOwnCity(to))
						this.marching.Add(unit.Id);

					Log?.Invoke($"invasion: {TypeOf(unit).Name} landed at {Where(to)}");
					return true;
				}

				this.badLandings.Add(to);
				this.landings.RemoveAll(l => l.Land == to);
			}

			return false;
		}

		private static readonly bool Ferries = Environment.GetEnvironmentVariable("FER") != "0";

		/// <summary>Enough attackers for a landing stand at the port</summary>
		private bool ArmyWaits => Ferries && this.bySea && this.turn.Units.Count(u => IsSoldier(u) && Place(u) == this.port) >= GroupSize;

		/// <summary>A ship for the attackers from any city on the port's sea, and a defender from the port to go with them.</summary>
		private int? ForTheFerries(CityState city, UnitType[] units)
		{
			int waiting = this.turn.Units.Count(u => IsSoldier(u) && Place(u) == this.port), at = Place(city);
			int hold = this.turn.Units.Where(u => IsShip(u) && TypeOf(u).Hold >= 3 && u.Id != this.scoutShip &&
				!this.turn.Units.Exists(p => Place(p) == Place(u) && this.seaBound.Contains(p.Id) && !IsWarCargo(p))).Sum(u => TypeOf(u).Hold);
			hold += this.turn.Cities.Where(c => c.Index != city.Index && c.Building.UnitType is int t && this.hello.UnitTypes[t] is { Domain: 2, Hold: >= 3 })
				.Sum(c => this.hello.UnitTypes[c.Building.UnitType!.Value].Hold);

			UnitType? ship = units.Where(u => u is { Domain: 2, Hold: >= 3 }).OrderByDescending(u => u.Hold * 100 / u.Cost).FirstOrDefault();

			if (ship != null && city.Shields >= 4 && (at == this.port || SharesSea(at)) && hold < Math.Min(waiting + 2, 16))
				return ship.Id;

			if (at == this.port && this.turn.Units.Count(u => IsGuard(u) && Place(u) == this.port) < WantedGuards(city) + 1 + waiting / 5)
				return units.Where(u => u is { Domain: 0, Role: 1 }).OrderByDescending(u => u.Defense * 100 - u.Cost).FirstOrDefault()?.Id;

			return null;
		}

		/// <summary>A ship for the attackers, or a defender to go with them.</summary>
		private int? ForTheInvasion(CityState city, UnitType[] units)
		{
			if (ArmyWaits)
				return ForTheFerries(city, units);

			if (!this.bySea || Place(city) != this.port || city.Shields < 2)
				return null;

			UnitType? ship = units.Where(u => u is { Domain: 2, Hold: >= 3 }).OrderByDescending(u => u.Hold * 100 / u.Cost).FirstOrDefault();
			int hold = this.turn.Units.Where(u => IsShip(u) && TypeOf(u).Hold >= 3 && !(ScoutShips && u.Id == this.scoutShip)).Sum(u => TypeOf(u).Hold);

			if (ship != null && hold < FleetHold)
				return ship.Id;

			// somebody has to defend the landed
			if (this.turn.Units.Count(u => IsGuard(u) && Place(u) == this.port) < WantedGuards(city) + 1 + hold / 6)
				return units.Where(u => u is { Domain: 0, Role: 1 }).OrderByDescending(u => u.Defense * 100 - u.Cost).FirstOrDefault()?.Id;

			return null;
		}
	}
}
