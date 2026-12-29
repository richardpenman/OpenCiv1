using OpenCiv1.Graphics;
using System.Collections.Generic;

namespace OpenCiv1.Bots
{
	/// <summary>
	/// The game as one civilization sees it, for a bot: read only, and only what a player in its place could know.
	/// </summary>
	public class GameView
	{
		private readonly OpenCiv1Game game;

		public GameView(OpenCiv1Game game, int playerID)
		{
			this.game = game;
			this.PlayerID = playerID;
		}

		public const int MapWidth = 80;
		public const int MapHeight = 50;

		public int PlayerID { get; }
		public int Turn => this.game.GameData.TurnCount;
		public int Year => this.game.GameData.Year;
		public int Coins => Me.Coins;
		public GovernmentTypeEnum Government => Me.GovernmentType;
		public int TechnologyCount => Me.DiscoveredTechnologyCount;

		private Player Me => this.game.GameData.Players[this.PlayerID];

		public bool HasTechnology(TechnologyAdvanceEnum technology) =>
			this.game.GameEngine.F0_1ade_22b5_PlayerHasTechnology(this.PlayerID, technology);

		/// <summary>The two technologies (or None) needed to learn this one.</summary>
		public (TechnologyAdvanceEnum First, TechnologyAdvanceEnum Second) Requirements(TechnologyAdvanceEnum technology) =>
			(this.game.GameData.TechnologyAdvances[(int)technology].RequiresTechnologyAdvance1,
			this.game.GameData.TechnologyAdvances[(int)technology].RequiresTechnologyAdvance2);

		/// <summary>At peace with that civilization? (Barbarians, player 0, never are.)</summary>
		public bool AtPeaceWith(int playerID) => playerID != 0 && Me.Diplomacy[playerID].HasFlag(DiplomacyFlagsEnum.Peace);

		public bool IsActive(int playerID) => (this.game.GameData.ActiveCivilizations & (1 << playerID)) != 0;

		#region The map (X wraps round the world)

		public static int WrapX(int x) => ((x % MapWidth) + MapWidth) % MapWidth;

		public static bool OnMap(int y) => y >= 0 && y < MapHeight;

		/// <summary>Has this civilization seen the square?</summary>
		public bool IsKnown(int x, int y) => OnMap(y) && (this.game.GameData.MapVisibility[WrapX(x), y] & (1 << this.PlayerID)) != 0;

		/// <summary>The square's terrain, or Invalid where it has not been seen.</summary>
		public TerrainTypeEnum Terrain(int x, int y) =>
			IsKnown(x, y) ? this.game.MapManagement.GetTerrainType(WrapX(x), y) : TerrainTypeEnum.Invalid;

		/// <summary>The moves a land unit needs to enter this terrain without a road.</summary>
		public int MoveCost(TerrainTypeEnum terrain) => this.game.GameData.Terrains[(int)terrain].MovementCost;

		/// <summary>How good a city would be there (0 to 15, as the original's AI rates it), or -1 where it has not been seen.</summary>
		public int CitySiteScore(int x, int y) =>
			IsKnown(x, y) ? this.game.MapManagement.GetBuildLocationScore(WrapX(x), y) : -1;

		public int Distance(int x, int y, int x1, int y1) => this.game.MapManagement.GetMoveCount(new GPoint(WrapX(x), y), new GPoint(WrapX(x1), y1));

		/// <summary>The step of a direction from 1 to 8 (1 up, then clockwise).</summary>
		public (int X, int Y) Step(int direction) => (this.game.MoveDirections[direction].X, this.game.MoveDirections[direction].Y);

		#endregion

		#region Units and cities

		public UnitDefinition Definition(UnitTypeEnum type) => this.game.GameData.Units[(int)type];

		/// <summary>This civilization's units.</summary>
		public IEnumerable<UnitInfo> MyUnits => Units(this.PlayerID, true);

		/// <summary>The other civilizations' units this one can see (barbarians' too).</summary>
		public IEnumerable<UnitInfo> OtherUnits
		{
			get
			{
				for (int i = 0; i < this.game.GameData.PlayerCount; i++)
				{
					if (i == this.PlayerID)
						continue;

					foreach (UnitInfo unit in Units(i, false))
						yield return unit;
				}
			}
		}

		public UnitInfo MyUnit(int unitID) => new(this.PlayerID, unitID, Me.Units[unitID]);

		private IEnumerable<UnitInfo> Units(int playerID, bool all)
		{
			Unit[] units = this.game.GameData.Players[playerID].Units;

			for (int i = 0; i < 128; i++)
			{
				if (units[i].UnitType != UnitTypeEnum.None && (all || (units[i].VisibleByPlayer & (1 << this.PlayerID)) != 0))
					yield return new UnitInfo(playerID, i, units[i]);
			}
		}

		public IEnumerable<CityInfo> MyCities => Cities(true);

		/// <summary>The other civilizations' cities on squares this one has seen, at the size it last saw.</summary>
		public IEnumerable<CityInfo> OtherCities => Cities(false);

		public CityInfo MyCity(int cityID) => new(this.game.GameData.Cities[cityID], true);

		private IEnumerable<CityInfo> Cities(bool mine)
		{
			foreach (City city in this.game.GameData.Cities)
			{
				if (city.Status != CityStatusEnum.Invalid && (city.PlayerID == this.PlayerID) == mine &&
					(mine || (IsKnown(city.Position.X, city.Position.Y) && city.VisibleSize > 0)))
				{
					yield return new CityInfo(city, mine);
				}
			}
		}

		#endregion
	}

	public readonly struct UnitInfo
	{
		public UnitInfo(int playerID, int id, Unit unit)
		{
			this.PlayerID = playerID;
			this.ID = id;
			this.Type = unit.UnitType;
			this.X = unit.Position.X;
			this.Y = unit.Position.Y;
			this.RemainingMoves = unit.RemainingMoves;
			this.IsFortified = (unit.Status & (UnitStatusEnum.Fortified | UnitStatusEnum.Fortifying)) != UnitStatusEnum.None;
			this.IsVeteran = unit.Status.HasFlag(UnitStatusEnum.Veteran);
		}

		public int PlayerID { get; }
		public int ID { get; }
		public UnitTypeEnum Type { get; }
		public int X { get; }
		public int Y { get; }

		/// <summary>Moves left this turn, in thirds of a square.</summary>
		public int RemainingMoves { get; }
		public bool IsFortified { get; }
		public bool IsVeteran { get; }
	}

	public readonly struct CityInfo
	{
		public CityInfo(City city, bool mine)
		{
			this.PlayerID = city.PlayerID;
			this.ID = city.ID;
			this.X = city.Position.X;
			this.Y = city.Position.Y;
			this.Size = mine ? city.ActualSize : city.VisibleSize;
			this.Production = mine ? city.CurrentProductionID : 0;
			this.Shields = mine ? city.ShieldsCount : 0;
			this.InDisorder = mine && city.Status.HasFlag(CityStatusEnum.CivilDisorder);
			this.improvements = mine ? city.ImprovementFlags : 0;
			// units fortified at home are kept with the city, two at most, and not among the player's units
			this.HomeDefenders = 0;

			if (mine)
			{
				foreach (int unit in city.FirstFortifiedCityUnits)
				{
					if (unit != -1)
						this.HomeDefenders++;
				}
			}
		}

		private readonly long improvements;

		public int PlayerID { get; }
		public int ID { get; }
		public int X { get; }
		public int Y { get; }
		public int Size { get; }

		/// <summary>What one's own city builds: a UnitTypeEnum number, or minus an improvement's number.</summary>
		public int Production { get; }
		public int Shields { get; }
		public bool InDisorder { get; }
		public int HomeDefenders { get; }

		/// <summary>Has one's own city this improvement (its number, from 1 to 24)?</summary>
		public bool HasImprovement(int number) => (this.improvements & (1L << (number - 1))) != 0;
	}
}
