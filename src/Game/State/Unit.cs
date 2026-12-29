using OpenCiv1.Graphics;
using System;

namespace OpenCiv1
{
	public class Unit
	{
		public int ID = -1;
		public UnitTypeEnum UnitType = UnitTypeEnum.None;
		public UnitStatusEnum Status = UnitStatusEnum.None;
		public GPoint Position = new GPoint(-1);
		private short _remainingMoves = 0;
		public short SpecialMoves = 0;
		public short NextUnitID = 0;
		public short PlayerID = 0;
		public short HomeCityID = 0;
		
		public ushort VisibleByPlayer = 0;

		private GPoint goToDestination = new GPoint(-1);
		private short goToNextDirection = 0;
		private Stack<GPoint> goToPath = new Stack<GPoint>();

		public void ClearStatusFlags(UnitStatusEnum status)
		{
			this.Status |= status;
			this.Status ^= status;
		}

		public bool TestStatusFlags(UnitStatusEnum status)
		{
			return (this.Status & status) != status;
		}

		public static Unit FromStream(int id, Stream stream, bool bigGame)
		{
			Unit unit = new Unit();

			unit.ID = id;
			unit.Status = (UnitStatusEnum)LoadAndSave.ReadUInt8(stream);
			unit.Position = new((sbyte)LoadAndSave.ReadUInt8(stream), (sbyte)LoadAndSave.ReadUInt8(stream));
			unit.UnitType = (UnitTypeEnum)((sbyte)LoadAndSave.ReadUInt8(stream));
			unit._remainingMoves = (sbyte)LoadAndSave.ReadUInt8(stream);
			unit.SpecialMoves = (sbyte)LoadAndSave.ReadUInt8(stream);
			unit.goToDestination = new((sbyte)LoadAndSave.ReadUInt8(stream), (sbyte)LoadAndSave.ReadUInt8(stream));
			unit.goToNextDirection = (sbyte)LoadAndSave.ReadUInt8(stream);
			unit.VisibleByPlayer = bigGame ? LoadAndSave.ReadUInt16(stream) : LoadAndSave.ReadUInt8(stream);
			unit.NextUnitID = (sbyte)LoadAndSave.ReadUInt8(stream);
			unit.HomeCityID = LoadAndSave.ReadCityID(stream, bigGame);

			return unit;
		}

		public void ToStream(Stream stream, bool bigGame)
		{
			stream.WriteByte((byte)this.Status);
			stream.WriteByte((byte)((sbyte)this.Position.X));
			stream.WriteByte((byte)((sbyte)this.Position.Y));
			stream.WriteByte((byte)((sbyte)this.UnitType));
			stream.WriteByte((byte)((sbyte)this._remainingMoves));
			stream.WriteByte((byte)((sbyte)this.SpecialMoves));
			stream.WriteByte((byte)((sbyte)this.goToDestination.X));
			stream.WriteByte((byte)((sbyte)this.goToDestination.Y));
			stream.WriteByte((byte)((sbyte)this.goToNextDirection));
			stream.WriteByte((byte)(this.VisibleByPlayer & 0xff));

			if (bigGame)
				stream.WriteByte((byte)(this.VisibleByPlayer >> 8));

			stream.WriteByte((byte)((sbyte)this.NextUnitID));
			stream.WriteByte((byte)this.HomeCityID);
		}

		public short RemainingMoves
		{
			get => this._remainingMoves;
			set => this._remainingMoves = value;
		}

		public GPoint GoToDestination
		{
			get => this.goToDestination;
			set
			{
				if (value != this.goToDestination)
				{
					this.goToPath.Clear();
				}

				this.goToDestination = value;
			}
		}

		public Stack<GPoint> GoToPath { get => this.goToPath; }

		public short GoToNextDirection
		{
			get => this.goToNextDirection;
			set 
			{
				if (this.goToNextDirection != value)
				{
					if (value == -1)
					{
						// Clear established go to path, and find a new path to a destination
						this.goToPath.Clear();
					}

					this.goToNextDirection = value;
				}
			}
		}
	}
}
