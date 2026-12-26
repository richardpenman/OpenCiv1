using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenCiv1.Bots.Protocol
{
	/// <summary>The strategist's campaigns: groups of attackers that take the cities of the rivals it can walk to.</summary>
	public partial class Strategist
	{
		// the city to take and the own city where the attackers gather, by square; and those on the way
		private int target = -1, rally = -1;
		private readonly HashSet<int> marching = new();
		private bool neighbours = false;
		private int neighboursOn = -999;
		private static readonly int WarGovernment = int.Parse(Environment.GetEnvironmentVariable("WGV") ?? "30");
		private static readonly int WarFrom = int.Parse(Environment.GetEnvironmentVariable("WAR") ?? "50");
		private static readonly double ArmySize = double.Parse(Environment.GetEnvironmentVariable("ARM") ?? "2");
		private int plannedOn = -99;

		// the rivals' cities are held by one or two militia or phalanxes for the first two thousand years: chariots take them
		private static readonly bool Rushes = Environment.GetEnvironmentVariable("RSH") == "1";
		private static readonly int FirstWave = int.Parse(Environment.GetEnvironmentVariable("RSW") ?? "4");
		private static readonly int RushFrom = int.Parse(Environment.GetEnvironmentVariable("RSF") ?? "20");
		private static readonly string[] RushPlan = ["The Wheel", "Bronze Working", "Alphabet", "Masonry", "Mathematics"];
		private static readonly string[] SeaPlan = ["The Wheel", "Bronze Working", "Alphabet", "Map Making", "Masonry", "Mathematics", "Ceremonial Burial", "Mysticism", "Astronomy", "Navigation"];

		private bool Fighting => Rushing && (this.neighbours || (SeaWar && this.bySea && this.target >= 0));

		private static readonly bool WheelFirst = Environment.GetEnvironmentVariable("RSS") == "1";
		private static readonly bool WheelSoon = Environment.GetEnvironmentVariable("RSN") != "0";
		private static readonly bool Breaks = Environment.GetEnvironmentVariable("BRK") != "0";
		private static readonly bool SeaWar = Environment.GetEnvironmentVariable("SEA") != "0";
		private static readonly bool AllIn = Environment.GetEnvironmentVariable("RSX") != "0";
		private static readonly int AllInCities = int.Parse(Environment.GetEnvironmentVariable("RSY") ?? "4");
		private static readonly int SoonCities = int.Parse(Environment.GetEnvironmentVariable("RSC") ?? "3");
		private static readonly int ArmyShare = int.Parse(Environment.GetEnvironmentVariable("RSA") ?? "3");

		private bool Rushing => Rushes && Tactic == "D" && this.turn.Number < WarUntil;

		private bool IsSoldier(UnitState unit) => TypeOf(unit) is { Domain: 0, Role: 0, Attack: >= 4 };

		private UnitType? BestSoldier(IEnumerable<UnitType> units) =>
			units.Where(u => u is { Domain: 0, Role: 0, Attack: >= 4 }).OrderByDescending(u => u.Attack * 10 - u.Cost / 10).FirstOrDefault();

		#region Statecraft

		// peace with who is stronger, war against who is weaker, one at a time
		private static readonly bool Statecraft = Environment.GetEnvironmentVariable("DPL") != "0";
		private readonly Dictionary<int, int> lostTo = new();

		/// <summary>Remembers who took a city of this civilization</summary>
		private void NoteLosses(Turn now)
		{
			foreach (CityState city in this.turn.Cities.Where(c => !now.Cities.Exists(n => n.X == c.X && n.Y == c.Y)))
			{
				int taker = now.SeenCities.Find(c => c.X == city.X && c.Y == city.Y)?.Owner ??
					now.SeenUnits.Where(u => Math.Abs(u.X - city.X) <= 1 && Math.Abs(u.Y - city.Y) <= 1).Select(u => u.Owner).FirstOrDefault(-1);

				if (taker > 0)
					this.lostTo[taker] = now.Number;
			}
		}

		private bool LosingTo(int civ)
		{
			if (this.lostTo.TryGetValue(civ, out int lost) && this.turn.Number - lost < 20)
				return true;

			// its attackers before the gates against the guards there
			int attack = 0, defense = 0;

			foreach (CityState city in this.turn.Cities)
			{
				int near = this.turn.SeenUnits.Where(u => u.Owner == civ && Math.Abs(u.Y - city.Y) <= 2 && Math.Abs(u.X - city.X) <= 2).Sum(u => this.hello.UnitTypes[u.Type].Attack);

				if (near > 0)
				{
					attack += near;
					defense += this.turn.Units.Where(u => Place(u) == Place(city)).Sum(u => TypeOf(u).Defense) * (HasImprovement(city, "City Walls") ? 3 : 1);
				}
			}

			return attack > defense * 1.5;
		}

		private readonly Dictionary<int, int> spokeOn = new();

		/// <summary>
		/// Asks who is winning for peace: a land unit that comes to stand beside one of theirs meets their leader, who
		/// talks again 16 turns after the last time. A city's only guards stay where they are.
		/// </summary>
		private bool Parley(UnitState unit)
		{
			int at = Place(unit);

			if (unit.MovesLeft <= 0 || IsSea(at) || this.turn.Cities.Find(c => Place(c) == at) is CityState here && Garrison(at) <= Math.Max(1, WantedGuards(here) - 1))
				return false;

			foreach (SeenUnit other in this.turn.SeenUnits.Where(u => u.Owner > 0 && this.hello.UnitTypes[u.Type].Domain == 0))
			{
				int there = this.world.At(other.X, other.Y);

				if (AtPeace(other.Owner) || this.turn.Number - this.spokeOn.GetValueOrDefault(other.Owner, -99) < 16 || IsSea(there) || !LosingTo(other.Owner))
					continue;

				int[] beside = this.world.Near[there];

				if (beside.Contains(at))
					continue;

				foreach (int square in this.world.Near[at])
				{
					if (!beside.Contains(square) || IsSea(square) || Blocked(square, false))
						continue;

					bool moved = Order(unit, "move", square).Ok;
					Log?.Invoke($"parley: {TypeOf(unit).Name} beside {TypeName(other)} of {other.Owner}: {(this.spokeOn.GetValueOrDefault(other.Owner, -99) == this.turn.Number ? "talked" : moved ? "no talk" : "no way")}");
					return moved;
				}
			}

			return false;
		}

		private string TypeName(SeenUnit unit) => this.hello.UnitTypes[unit.Type].Name;

		private int DefendersOf(int city) => Math.Max(1, this.turn.SeenUnits.Count(u => this.world.At(u.X, u.Y) == city));

		private int GroupFor(int city) => Math.Clamp(DefendersOf(city) * 2 + 2, 4, 10);

		private int OwnerOf(int city) => this.turn.SeenCities.Find(c => this.world.At(c.X, c.Y) == city)?.Owner ?? -1;

		/// <summary>The army is large enough to take the city it is meant for, and nobody takes this civilization's</summary>
		private bool Winning(int civ) => this.target >= 0 && OwnerOf(this.target) == civ && Soldiers >= GroupFor(this.target) && !LosingTo(civ);

		/// <summary>How much less inviting a rival's city is: the weakest first, and no second war</summary>
		private double Reluctance(SeenCity city, int before)
		{
			int enemy = OwnerOf(before);

			return DefendersOf(this.world.At(city.X, city.Y)) * 4 + this.turn.SeenCities.Count(c => c.Owner == city.Owner) * 2 + (enemy > 0 && enemy != city.Owner ? 25 : 0) +
				(AtPeace(city.Owner) && this.turn.SeenCities.Exists(c => c.Owner > 0 && !AtPeace(c.Owner)) ? 15 : 0);
		}

		#endregion

		/// <summary>Chooses the city to take next, when the best attackers are strong enough for the defenders seen.</summary>
		private void PlanWar()
		{
			HashSet<int> alive = this.turn.Units.Select(u => u.Id).ToHashSet();
			this.marching.RemoveWhere(id => !alive.Contains(id));

			bool gone = this.target >= 0 && !this.turn.SeenCities.Exists(c => this.world.At(c.X, c.Y) == this.target && c.Owner != 0);

			if (gone)
				this.marching.Clear();

			if (gone || this.turn.Number - this.plannedOn >= 8)
			{
				this.plannedOn = this.turn.Number;
				ChooseTarget();
			}

			if (this.turn.Number % 10 == 0 && this.neighbours)
				Log?.Invoke($"campaign: target {(this.target < 0 ? "none" : Where(this.target))} from {Where(this.rally)}, soldiers {Soldiers}, marching {this.marching.Count}, at the rally {this.turn.Units.Count(u => IsSoldier(u) && Place(u) == this.rally)}");

			PlanInvasion();

			if (Rushing && this.neighbours && this.target < 0 && this.turn.Number % 10 == 0)
				Log?.Invoke($"no target: {this.why}");

			if (this.target < 0)
			{
				this.marching.Clear();
				return;
			}

			if (this.bySea && this.rally == this.port)
				return;

			// a group large enough leaves together, with somebody who can defend it
			UnitState[] ready = this.turn.Units.Where(u => IsSoldier(u) && Place(u) == this.rally && !this.marching.Contains(u.Id)).ToArray();

			if (ready.Length >= (this.marching.Count > 0 ? 2 : Statecraft ? GroupFor(this.target) : Rushing ? FirstWave : 4))
			{
				foreach (UnitState soldier in ready)
					this.marching.Add(soldier.Id);

				Log?.Invoke($"campaign: {ready.Length} leave {Where(this.rally)} for {Where(this.target)}, {this.marching.Count} under way");
				UnitState? escort = this.turn.Units.Where(u => IsGuard(u) && Place(u) == this.rally).Skip(1).FirstOrDefault();

				if (escort != null && !this.turn.Units.Exists(u => IsGuard(u) && this.marching.Contains(u.Id)))
					this.marching.Add(escort.Id);
			}
		}

		private void ChooseTarget()
		{
			int before = this.target;
			(this.target, this.neighbours) = (-1, false);

			if (this.turn.Cities.Count < (Rushing ? 2 : 4) || ShipTime)
				return;

			Dictionary<int, int> own = this.turn.Cities.ToDictionary(Place, c => c.Size);
			SeenCity[] rivals = this.turn.SeenCities.Where(c => c.Owner != 0).ToArray();
			HashSet<int> cities = rivals.Select(c => this.world.At(c.X, c.Y)).ToHashSet();
			double bestValue = double.MaxValue;
			bool senate = this.turn.Civ.Government >= Republic;

			foreach (SeenCity rival in rivals)
			{
				int at = this.world.At(rival.X, rival.Y);
				var ways = this.world.Walk(at, 75, cities.Contains);
				int from = own.Keys.Where(ways.ContainsKey).OrderBy(c => ways[c].Cost).FirstOrDefault(-1);

				if (from < 0)
					continue;

				double value = ways[from].Cost + (AtPeace(rival.Owner) ? senate ? 200 : 9 : 0) - (at == before ? 15 : 0) + (this.refused.TryGetValue(at, out int no) && this.turn.Number - no < 20 ? 100 : 0);

				if (Statecraft && value < 150)
					value = Math.Min(149, value + Reluctance(rival, before));

				if (value < bestValue)
					(bestValue, this.target, this.rally) = (value, at, from);
			}

			this.neighbours = this.target >= 0;

			if (this.neighbours)
				this.neighboursOn = this.turn.Number;

			// (the senate allows no attack on friends)
			bool forbidden = bestValue > 150;

			if (!this.neighbours || (forbidden && senate))
			{
				(this.target, bestValue) = (-1, 0);
				forbidden = false;
				ChooseInvasion(before);
			}

			if (this.target < 0)
				return;

			int strength = this.turn.Cities.Select(c => BestSoldier(c.CanBuild.Units.Select(u => this.hello.UnitTypes[u]))?.Attack ?? 0).Max();
			int defense = this.turn.SeenUnits.Where(u => u.Owner != 0 && this.world.IsLand(this.world.At(u.X, u.Y))).Select(u => this.hello.UnitTypes[u.Type].Defense).DefaultIfEmpty(1).Max();

			// (overseas only what stands in the city matters)
			if (Rushing || this.world.Region[this.target] != this.world.Region[this.rally])
				defense = DefenseOf(this.target);

			if (strength < defense * 2 || this.turn.Number < (Rushing ? RushFrom : WarFrom) || (forbidden && this.turn.Number < 190))
				(this.why, this.target) = ($"{Where(this.target)} defense {defense} strength {strength} forbidden {forbidden}", -1);
		}

		private string why = "";

		private string Where(int at) => string.Join(',', this.world.Place(at));

		private bool Beside(int at) => this.target >= 0 && this.world.Near[at].Contains(this.target);

		private int Soldiers => this.turn.Units.Count(IsSoldier);

		/// <summary>An attacker for the campaign, if it needs one.</summary>
		private int? ForTheArmy(CityState city, UnitType[] units)
		{
			if (this.target < 0 || city.Shields < 2 || BestSoldier(units) is not UnitType soldier || (this.world.Region[Place(city)] != this.world.Region[this.rally] &&
				!(this.bySea && this.world.Region[Place(city)] == this.world.Region[this.port])))
				return null;

			int coming = this.turn.Cities.Count(c => c.Index != city.Index && c.Building.UnitType is int t && this.hello.UnitTypes[t] is { Domain: 0, Role: 0, Attack: >= 4 });

			return Soldiers + coming < Math.Max(6, this.turn.Cities.Count * (this.bySea ? InvasionArmy : ArmySize)) ? soldier.Id : null;
		}

		private readonly Dictionary<int, int> refused = new(), beaten = new();

		private bool HasOwn(int at) => IsOwnCity(at) || this.turn.Units.Exists(u => Place(u) == at);

		/// <summary>The squares beside foreign units: nobody walks from one of them to another.</summary>
		private bool[] Zones()
		{
			bool[] zones = new bool[this.world.Count];

			foreach (SeenUnit unit in this.turn.SeenUnits)
			{
				int at = this.world.At(unit.X, unit.Y);

				if (this.world.IsLand(at))
				{
					foreach (int near in this.world.Near[at])
						zones[near] = true;
				}
			}

			return zones;
		}

		/// <summary>Attacks an enemy on the open land beside it that it will probably beat.</summary>
		private bool ClearTheWay(UnitState soldier, double bestOdds = 1.0, bool friends = false)
		{
			int at = Place(soldier), best = -1;

			foreach (int next in this.world.Near[at])
			{
				SeenUnit[] enemies = this.turn.SeenUnits.Where(u => this.world.At(u.X, u.Y) == next).ToArray();

				if (enemies.Length == 0 || !this.world.IsLand(next) || (!friends && enemies.Any(e => AtPeace(e.Owner))) || this.turn.SeenCities.Exists(c => this.world.At(c.X, c.Y) == next))
					continue;

				double odds = TypeOf(soldier).Attack * (soldier.Veteran ? 12.0 : 8.0) /
					Math.Max(1, enemies.Max(e => this.hello.UnitTypes[e.Type].Defense) * this.hello.Terrain[Math.Min(this.world.Terrain[next], 11)].Defense * 6.0);

				if (odds > bestOdds)
					(best, bestOdds) = (next, odds);
			}

			return best >= 0 && Order(soldier, "move", best).Ok;
		}

		private void MoveSoldier(UnitState unit)
		{
			int index = unit.Index;
			bool guard = IsGuard(unit);

			for (int i = 0; i < 6 && Find(index) is UnitState soldier && soldier.MovesLeft > 0; i++)
			{
				int at = Place(soldier);

				if (MoveInvader(soldier))
					return;

				if (this.target >= 0 && this.marching.Contains(soldier.Id))
				{
					if (Beside(at))
					{
						if (IsOwnCity(this.target) && Order(soldier, "move", this.target).Ok)
							return;

						// with all its strength, or into a city nobody defends any more
						// friends, as long as the senate rules
						if (!guard && this.refused.TryGetValue(this.target, out int since) && this.turn.Number - since < 10)
							return;

						if (!guard && (soldier.MovesLeft >= 3 || !this.turn.SeenUnits.Exists(u => this.world.At(u.X, u.Y) == this.target)))
						{
							string against = string.Join(' ', this.turn.SeenUnits.Where(u => this.world.At(u.X, u.Y) == this.target).Select(u => this.hello.UnitTypes[u.Type].Name));
							if (!Order(soldier, "move", this.target).Ok)
							{
								this.refused[this.target] = this.turn.Number;
								return;
							}

							// a city that beats one attacker after another is left alone for a long time
							if (Find(index) is null)
							{
								this.beaten[this.target] = this.beaten.GetValueOrDefault(this.target) + 1;

								if (this.beaten[this.target] >= 4)
								{
									(this.refused[this.target], this.beaten[this.target]) = (this.turn.Number + 60, 0);
									this.plannedOn = -99;
								}
							}
							else
							{
								this.beaten[this.target] = this.beaten.GetValueOrDefault(this.target) - 1;
							}

							Log?.Invoke($"battle: {TypeOf(soldier).Name} against {against} at {Where(this.target)}: {(Find(index) is not UnitState after ? "lost" : Place(after) == this.target ? "CAPTURED" : "won")}");

							if (Find(index) is UnitState left && Place(left) == this.target)
								this.turn.SeenCities.RemoveAll(c => this.world.At(c.X, c.Y) == this.target);

							return;
						}

						if (guard && soldier.Orders is not (1 or 2))
							Order(soldier, "fortify");

						return;
					}

					if (!guard && soldier.MovesLeft >= 3 && ClearTheWay(soldier))
						return;

					bool[] zones = Zones();
					var ways = this.world.Walk(at, 150, IsForeign, closed: (from, to) => zones[from] && zones[to] && !HasOwn(to));
					int beside = this.world.Near[this.target].Where(ways.ContainsKey)
						.OrderBy(n => ways[n].Cost - this.hello.Terrain[Math.Min(this.world.Terrain[n], 11)].Defense * 2).FirstOrDefault(-1);

					if (beside < 0)
					{
						// through those who bar the way
						ways = this.world.Walk(at, 150, IsForeign);
						beside = this.world.Near[this.target].Where(ways.ContainsKey).OrderBy(n => ways[n].Cost).FirstOrDefault(-1);

						if (beside >= 0 && Order(soldier, "move", World.FirstStep(ways, at, beside)).Ok)
							continue;

						// (those one is at peace with don't let anybody pass either, and the treaty is broken at the city anyway)
						if (Breaks && !guard && beside >= 0 && Find(index)?.MovesLeft >= 3 && this.turn.Civ.Government < Republic && ClearTheWay(soldier, 0.6, true))
							return;

						if (!guard && soldier.MovesLeft >= 3 && ClearTheWay(soldier, 0.6))
							return;
					}

					if (beside < 0)
					{
						Log?.Invoke($"march: no way from {Where(at)} to {Where(this.target)}");
						return;
					}

					int step = World.FirstStep(ways, at, beside);
					Result moved = Order(soldier, "move", step);

					if (!moved.Ok)
					{
						if (Breaks && !guard && soldier.MovesLeft >= 3 && this.turn.Civ.Government < Republic && ClearTheWay(soldier, 0.6, true))
							return;

						// a city that bars the way is taken first
						if (Breaks && !guard && this.turn.Civ.Government < Republic && this.world.Near[at].FirstOrDefault(n => n != this.target &&
							this.turn.SeenCities.Exists(c => c.Owner != 0 && this.world.At(c.X, c.Y) == n) && !(this.refused.TryGetValue(n, out int lately) && this.turn.Number - lately < 20), -1) is >= 0 and int bar)
						{
							Log?.Invoke($"campaign: {Where(bar)} bars the way to {Where(this.target)}");
							this.refused[this.target] = this.turn.Number;
							(this.target, this.plannedOn) = (bar, this.turn.Number);
							continue;
						}

						Log?.Invoke($"march: {TypeOf(soldier).Name} cannot go from {Where(at)} to {Where(step)}: {moved.Error}; seen near {string.Join(' ', this.turn.SeenUnits.Where(u => this.world.Near[at].Contains(this.world.At(u.X, u.Y))).Select(u => $"{this.hello.UnitTypes[u.Type].Name}@{u.X},{u.Y}"))}");
						return;
					}

					continue;
				}

				int home = this.target >= 0 ? this.rally : -1;

				if (home < 0)
				{
					// peace: they only cost shields
					if (IsOwnCity(at) && this.turn.Civ.Government >= Republic && this.danger[at] == 0)
					{
						Order(soldier, "disband");
						return;
					}

					var ways = this.world.Walk(at, 120, IsForeign);
					home = this.turn.Cities.Select(Place).Where(ways.ContainsKey).OrderBy(c => ways[c].Cost).FirstOrDefault(-1);
				}

				if (home >= 0 && at != home)
				{
					Travel(soldier, home, false);
					return;
				}

				if (soldier.Orders is not (1 or 2))
					Order(soldier, "fortify");

				return;
			}
		}
	}
}
