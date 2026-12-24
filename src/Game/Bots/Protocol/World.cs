using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenCiv1.Bots.Protocol
{
	/// <summary>
	/// What a bot remembers of the map, by square number (y * width + x). The way squares touch comes from the game's
	/// own directions, so it works for the square map of Civ1 and the diamond map of Civ2.
	/// </summary>
	public class World
	{
		public const int Ocean = 10;
		private const int Desert = 0, Plains = 1, Grassland = 2, Forest = 3, Hills = 4, Mountains = 5, River = 11;

		private readonly Hello hello;
		private readonly int width;
		private readonly int height;
		private readonly int[] seen;
		private int search = 0;

		/// <summary>The terrain of each square, -1 when it was never seen</summary>
		public int[] Terrain { get; }
		public int[] Flags { get; }
		public bool[] Special { get; }
		public bool[] RiverHere { get; }
		public bool[] Hut { get; }

		/// <summary>The neighbours of each square</summary>
		public int[][] Near { get; }

		/// <summary>The squares of a city at each square, in the order of the bits of CityState.Worked (-1: off the map)</summary>
		public int[][] CitySquares { get; }

		/// <summary>The part of the known map (land or sea) a square belongs to</summary>
		public int[] Region { get; }
		public Dictionary<int, int> RegionSize { get; } = new();

		public World(Hello hello)
		{
			this.hello = hello;
			this.width = hello.Map.Width;
			this.height = hello.Map.Height;
			int count = this.width * this.height;
			this.seen = new int[count];
			Terrain = Enumerable.Repeat(-1, count).ToArray();
			Flags = new int[count];
			Special = new bool[count];
			RiverHere = new bool[count];
			Hut = new bool[count];
			Region = new int[count];
			Near = Enumerable.Range(0, count).Select(at => hello.Directions.Select(d => Step(at, d)).Where(to => to >= 0).ToArray()).ToArray();
			CitySquares = Enumerable.Range(0, count).Select(at => hello.CitySquares.Select(d => Step(at, d)).ToArray()).ToArray();
		}

		public int Count => Terrain.Length;

		public int At(int x, int y) => y * this.width + x;

		public int[] Place(int at) => [at % this.width, at / this.width];

		private int Step(int at, int[] by)
		{
			int x = at % this.width + by[0], y = at / this.width + by[1];

			if (y < 0 || y >= this.height || (this.hello.Map.Flat && (x < 0 || x >= this.width)))
				return -1;

			return At((x + this.width) % this.width, y);
		}

		public bool IsLand(int at) => Terrain[at] >= 0 && Terrain[at] != Ocean;

		public bool Has(int at, int flag) => (Flags[at] & flag) != 0;

		public void Learn(List<int[]>? squares)
		{
			foreach (int[] square in squares ?? [])
			{
				int at = At(square[0], square[1]);
				Terrain[at] = square[2];
				Special[at] = square[3] != 0;
				RiverHere[at] = square[4] != 0;
				Flags[at] = square[5];
				Hut[at] = square[6] != 0;
			}
		}

		/// <summary>Numbers the connected parts of the known land and sea.</summary>
		public void FindRegions()
		{
			Array.Fill(Region, 0);
			RegionSize.Clear();
			Queue<int> open = new();
			int region = 0;

			for (int start = 0; start < Count; start++)
			{
				if (Terrain[start] < 0 || Region[start] != 0)
					continue;

				Region[start] = ++region;
				open.Enqueue(start);
				int size = 0;

				while (open.TryDequeue(out int at))
				{
					size++;

					foreach (int next in Near[at])
					{
						if (Terrain[next] >= 0 && Region[next] == 0 && IsLand(next) == IsLand(start))
						{
							Region[next] = region;
							open.Enqueue(next);
						}
					}
				}

				RegionSize[region] = size;
			}
		}

		/// <summary>The squares within some steps, nearest first, with their distance.</summary>
		public IEnumerable<(int At, int Steps)> Around(int start, int steps)
		{
			int mark = ++this.search;
			this.seen[start] = mark;
			List<(int At, int Steps)> found = [(start, 0)];

			for (int i = 0; i < found.Count; i++)
			{
				(int at, int distance) = found[i];

				if (distance == steps)
					continue;

				foreach (int next in Near[at])
				{
					if (this.seen[next] != mark)
					{
						this.seen[next] = mark;
						found.Add((next, distance + 1));
					}
				}
			}

			return found;
		}

		/// <summary>The cost of the known land from a square, in thirds of a move, up to a limit; and the step before each.</summary>
		public Dictionary<int, (int Cost, int From)> Walk(int start, int limit, Func<int, bool> blocked, bool water = false,
			Func<int, bool>? dock = null, Func<int, int, bool>? closed = null)
		{
			Dictionary<int, (int Cost, int From)> found = new() { [start] = (0, start) };
			PriorityQueue<int, int> open = new();
			open.Enqueue(start, 0);

			while (open.TryDequeue(out int at, out int cost))
			{
				if (cost > found[at].Cost)
					continue;

				foreach (int next in Near[at])
				{
					if (Terrain[next] < 0 || (IsLand(next) == water && dock?.Invoke(next) != true) || blocked(next) || closed?.Invoke(at, next) == true)
						continue;

					int step = water ? 3 : Has(at, SquareFlags.Railroad) && Has(next, SquareFlags.Railroad) ? 0 :
						Has(at, SquareFlags.Road) && Has(next, SquareFlags.Road) ? 1 : 3 * this.hello.Terrain[Math.Min(Terrain[next], 11)].MoveCost;
					int total = cost + step;

					if (total <= limit && (!found.TryGetValue(next, out var known) || total < known.Cost))
					{
						found[next] = (total, at);
						open.Enqueue(next, total);
					}
				}
			}

			return found;
		}

		/// <summary>The first step on the way to a square that Walk found.</summary>
		public static int FirstStep(Dictionary<int, (int Cost, int From)> found, int start, int to)
		{
			while (found[to].From != start)
				to = found[to].From;

			return to;
		}

		/// <summary>What a square gives as it is now: twice the food, twice the shields, and trade.</summary>
		public (int Food, int Shields, int Trade) Yield(int at, bool despotism)
		{
			int terrain = Terrain[at];

			if (terrain < 0)
				return (0, 0, 0);

			bool irrigated = Has(at, SquareFlags.Irrigation), mine = Has(at, SquareFlags.Mine), road = Has(at, SquareFlags.Road);
			bool special = Special[at];

			(int food, int shields, int trade) = terrain switch
			{
				Desert => (special ? 3 : 0, 1, road ? 1 : 0),
				Plains => (1, special ? 3 : 1, road ? 1 : 0),
				Grassland => (2, special ? 1 : 0, road ? 1 : 0),
				Forest => (special ? 3 : 1, 2, 0),
				Hills => (1, special ? 2 : 0, 0),
				Mountains => (0, 1, special ? 5 : 0),
				6 => (special ? 3 : 1, 0, 0),
				7 => (special ? 2 : 0, 0, 0),
				8 => (1, special ? 4 : 0, 0),
				9 => (1, 0, special ? 4 : 0),
				Ocean => (special ? 3 : 1, 0, 2),
				_ => (2, special ? 1 : 0, 1)
			};

			if (irrigated && terrain != Ocean)
				food++;

			if (mine)
				shields += terrain == Hills ? 3 : 1;

			if (despotism)
				(food, shields, trade) = (food > 2 ? food - 1 : food, shields > 2 ? shields - 1 : shields, trade > 2 ? trade - 1 : trade);

			return (food, shields, trade);
		}

		/// <summary>How good a city at a square would be. Squares other cities use count for little.</summary>
		public double SiteValue(int at, int[] use)
		{
			if (!IsLand(at) || Terrain[at] is Mountains or 7 or 6)
				return 0;

			List<double> values = new();
			bool coast = false, sweet = false;

			foreach (int square in CitySquares[at])
			{
				if (square < 0 || Terrain[square] < 0)
					continue;

				(int food, int shields, int trade) = Yield(square, false);
				double value = food * 3 + shields * 2.5 + trade * 1.5;

				// what it can become
				if (Terrain[square] is Plains or Grassland or River)
					value += 2;

				if (use[square] > 0)
					value *= 0.25;

				values.Add(value);
			}

			foreach (int next in Near[at])
			{
				coast |= Terrain[next] == Ocean;
				sweet |= Terrain[next] == River;
			}

			// the best eight count most: a city is seldom larger for a long time
			values.Sort((a, b) => b.CompareTo(a));
			double total = values.Take(8).Sum() + values.Skip(8).Sum() * 0.25;

			if (RiverHere[at] || Terrain[at] == Hills)
				total += 5;

			return total + (coast ? 5 : 0) + (sweet ? 2 : 0);
		}
	}
}
