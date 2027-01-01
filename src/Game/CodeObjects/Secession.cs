namespace OpenCiv1
{
	public class Secession
	{
		private OpenCiv1Game parent;

		public Secession(OpenCiv1Game parent)
		{
			this.parent = parent;
		}

		/// <summary>
		/// When prerequisites are fulfilled the nation will go into Secession (split in half)
		/// The new player is AI player
		/// </summary>
		/// <param name="playerID"></param>
		/// <returns>true is successful, otherwise false</returns>
		public bool F15_0000_0000_NationSecession(int playerID)
		{
			//this.oCPU.Log.EnterBlock($"F15_0000_0000({playerID})");

			// function body
			int[] groupPopulationSizes = new int[16];

			int newPlayerID = -1;

			for (int i = 1; i < this.parent.GameData.PlayerCount; i++)
			{
				if (this.parent.GameData.Players[i].UnitCount == 0 && this.parent.GameData.Players[i].CityCount == 0)
				{
					newPlayerID = i;
					break;
				}
			}
		
			if (newPlayerID == -1)
			{
				return false;
			}

			for (int i = 0; i < 16; i++)
			{
				groupPopulationSizes[i] = 0;
			}

			int oldMainCityGroupID = -1;
			int oldMainCityID = -1;
			int oldMainCityX = -1;
			int oldMainCityY = -1;

			for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
			{
				if (this.parent.GameData.Cities[i].Status != CityStatusEnum.Invalid && this.parent.GameData.Cities[i].PlayerID == playerID)
				{
					// Instruction address 0x0000:0x0086, size: 5
					int groupID = this.parent.MapManagement.F0_2aea_1942_GetGroupID(
						this.parent.GameData.Cities[i].Position.X, this.parent.GameData.Cities[i].Position.Y);

					groupPopulationSizes[groupID] += this.parent.GameData.Cities[i].ActualSize;

					if (this.parent.GameData.Cities[i].HasImprovement(ImprovementEnum.Palace))
					{
						if (oldMainCityGroupID == -1 || this.parent.GameData.Players[playerID].XStart == this.parent.GameData.Cities[i].Position.X)
						{
							// Instruction address 0x0000:0x00cc, size: 5
							oldMainCityGroupID = this.parent.MapManagement.F0_2aea_1942_GetGroupID(
								this.parent.GameData.Cities[i].Position.X, this.parent.GameData.Cities[i].Position.Y);

							oldMainCityX = this.parent.GameData.Cities[i].Position.X;
							oldMainCityY = this.parent.GameData.Cities[i].Position.Y;
							oldMainCityID = i;
						}
					}
				}
			}

			if (oldMainCityGroupID == -1)
			{
				return false;
			}
		
			this.parent.GameData.ActiveCivilizations |= (short)(0x1 << newPlayerID);
			this.parent.GameData.ActiveCivilizations ^= (short)(0x1 << newPlayerID);

			if (!this.parent.StartGameMenu.F5_0000_07c7_InitPlayerData(newPlayerID, true))
			{
				return false;
			}

			this.parent.GameData.ActiveCivilizations |= (short)(0x1 << newPlayerID);

			int nationalityID = this.parent.GameData.Players[newPlayerID].NationalityID;

			if (this.parent.GameData.IsBigGame)
			{
				// each nation has its own player
				this.parent.GameData.Players[newPlayerID].NationalityID = (short)GameData.NationOfPlayer(newPlayerID);
			}
			else if ((newPlayerID > this.parent.GameData.AIOpponentCount + 1) || (nationalityID & ((newPlayerID != 7) ? 1 : 0)) != 0 || nationalityID > 15)
			{
				// Instruction address 0x0000:0x0173, size: 5
				if (this.parent.GameRNG.Next(2) != 0)
				{
					this.parent.GameData.Players[newPlayerID].NationalityID = (short)newPlayerID;
				}
				else
				{
					this.parent.GameData.Players[newPlayerID].NationalityID = (short)(newPlayerID + 8);
				}

				if (this.parent.GameData.Players[newPlayerID].NationalityID >= 8)
				{
					this.parent.GameData.PlayerIdentityFlags |= (short)(0x1 << newPlayerID);
				}
			}
			else
			{
				this.parent.GameData.Players[newPlayerID].NationalityID ^= 8;
			}

			// Instruction address 0x0000:0x01bd, size: 5
			this.parent.GameData.Players[newPlayerID].Name = this.parent.GameData.Nations[this.parent.GameData.Players[newPlayerID].NationalityID].Leader;

			// Instruction address 0x0000:0x01d4, size: 5
			this.parent.GameData.Players[newPlayerID].Nationality = this.parent.GameData.Nations[this.parent.GameData.Players[newPlayerID].NationalityID].Nationality;

			// Instruction address 0x0000:0x01eb, size: 5
			this.parent.GameData.Players[newPlayerID].Nation = this.parent.GameData.Nations[this.parent.GameData.Players[newPlayerID].NationalityID].Nation;

			// Instruction address 0x0000:0x0241, size: 5
			this.parent.Array_30b8[0] = this.parent.GameData.Players[playerID].Nationality;

			// Instruction address 0x0000:0x0251, size: 5
			this.parent.Array_30b8[1] = this.parent.GameData.Players[newPlayerID].Nationality;

			this.parent.Var_2f9e_MessageBoxStyle = MenuBoxReportTypeEnum.ForeignMinisterReport;

			// Instruction address 0x0000:0x0281, size: 5
			this.parent.MenuBoxDialog.ShowDialog(
				this.parent.LanguageTools.F0_2f4d_044f_GetTextFromKingSection(((playerID == this.parent.GameData.HumanPlayerID) ? "*SCHISM" : "*ESCHISM")), 80, 80);

			int newTreasury = this.parent.GameData.Players[playerID].Coins / 2;
			this.parent.GameData.Players[newPlayerID].Coins = (short)newTreasury;
			this.parent.GameData.Players[playerID].Coins -= (short)newTreasury;

			int newMilitaryPower = this.parent.GameData.Players[playerID].MilitaryPower / 2;
			this.parent.GameData.Players[newPlayerID].MilitaryPower = (short)newMilitaryPower;

			this.parent.GameData.Players[newPlayerID].ResearchProgress = this.parent.GameData.Players[playerID].ResearchProgress;
			this.parent.GameData.Players[newPlayerID].DiscoveredTechnologyCount = this.parent.GameData.Players[playerID].DiscoveredTechnologyCount;
			this.parent.GameData.Players[newPlayerID].GovernmentType = this.parent.GameData.Players[playerID].GovernmentType;

			for (int i = 0; i < 5; i++)
			{
				this.parent.GameData.Players[newPlayerID].DiscoveredTechnologyFlags[i] = this.parent.GameData.Players[playerID].DiscoveredTechnologyFlags[i];
			}

			this.parent.GameData.Players[newPlayerID].ContactPlayerCount = (short)Math.Max(this.parent.GameData.TurnCount - 8, 0);
			this.parent.GameData.Players[playerID].Diplomacy[newPlayerID] |= DiplomacyFlagsEnum.Contact;
			this.parent.GameData.Players[newPlayerID].Diplomacy[playerID] |= DiplomacyFlagsEnum.Contact | DiplomacyFlagsEnum.Vendetta;

			int oldMainCityGroupSize = groupPopulationSizes[oldMainCityGroupID];
			int otherGroupSizeSum = 0;

			for (int i = 0; i < 16; i++)
			{
				if (groupPopulationSizes[i] != 0)
				{
					if (otherGroupSizeSum <= oldMainCityGroupSize && i != oldMainCityGroupID)
					{
						otherGroupSizeSum += groupPopulationSizes[i];

						groupPopulationSizes[i] = 2;
					}
					else
					{
						if (i != oldMainCityGroupID)
						{
							oldMainCityGroupSize += groupPopulationSizes[i];
						}

						groupPopulationSizes[i] = 1;
					}
				}
			}

			// (the nation that had this place before leaves its own total behind)
			this.parent.GameData.Players[newPlayerID].TotalCitySize = 0;

			int cityIDNewPlayer = -1;

			if (otherGroupSizeSum * 2 > oldMainCityGroupSize && otherGroupSizeSum <= oldMainCityGroupSize)
			{
				for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
				{
					if (this.parent.GameData.Cities[i].Status != CityStatusEnum.Invalid && this.parent.GameData.Cities[i].PlayerID == playerID)
					{
						// Instruction address 0x0000:0x03ce, size: 5
						int groupID = this.parent.MapManagement.F0_2aea_1942_GetGroupID(
							this.parent.GameData.Cities[i].Position.X, this.parent.GameData.Cities[i].Position.Y);

						if (groupPopulationSizes[groupID] == 2)
						{
							F15_0000_087f_SetCityOwner(i, newPlayerID);
						}
					}
				}
			}
			else
			{
				// this.oCPU.ReadInt16(this.oCPU.DS.UInt16, 0xdc6a) is always zero
				for (int i = 0; (i * 3) < this.parent.GameData.Players[playerID].TotalCitySize;)
				{
					int maximumDistance = 1;
					cityIDNewPlayer = -1;

					for (int j = 0; j < this.parent.GameData.Cities.Length; j++)
					{
						if (this.parent.GameData.Cities[j].Status != CityStatusEnum.Invalid && this.parent.GameData.Cities[j].PlayerID == playerID)
						{
							// Instruction address 0x0000:0x0431, size: 5
							int distance = this.parent.MapManagement.GetDistance(this.parent.GameData.Cities[j].Position, oldMainCityX, oldMainCityY);

							if (distance > maximumDistance)
							{
								maximumDistance = distance;
								cityIDNewPlayer = j;
							}
						}
					}

					if (cityIDNewPlayer != -1)
					{
						i += this.parent.GameData.Cities[cityIDNewPlayer].ActualSize;

						F15_0000_087f_SetCityOwner(cityIDNewPlayer, newPlayerID);
					}
					else
					{
						break;
					}
				}
			}

			this.parent.GameData.Players[playerID].TotalCitySize -= this.parent.GameData.Players[newPlayerID].TotalCitySize;

			for (int i = 0; i < 128; i++)
			{
				Unit unit = this.parent.GameData.Players[playerID].Units[i];

				if (unit.UnitType == UnitTypeEnum.None)
					continue;

				UnitTypeEnum unitType = unit.UnitType;
				int homeOwnerID = HomeCityOwner(playerID, unit);

				if (this.parent.MapManagement.F0_2aea_1585_GetVisibleTerrainImprovements(
					unit.Position.X, unit.Position.Y).HasFlag(TerrainImprovementFlagsEnum.City))
				{
					// a unit in a city belongs to the nation that now has the city
					// Instruction address 0x0000:0x0780, size: 5
					int cityOwnerID = this.parent.GameData.Cities[
						this.parent.MapManagement.GetCityByLocation(unit.Position.X, unit.Position.Y)].PlayerID;

					if (homeOwnerID != cityOwnerID || cityOwnerID == newPlayerID)
					{
						// Instruction address 0x0000:0x04cd, size: 5
						this.parent.UnitManagement.F0_1866_0f10_DeleteUnit(playerID, i);

						int newUnitID = CreateUnitOnSquare(cityOwnerID, unitType, unit);

						if (newUnitID != -1 && homeOwnerID == cityOwnerID)
						{
							this.parent.GameData.Players[cityOwnerID].Units[newUnitID].Status = unit.Status;
							this.parent.GameData.Players[cityOwnerID].Units[newUnitID].ClearStatusFlags(UnitStatusEnum.Sentry);
						}
					}
				}
				else
				{
					// a stack outside the cities goes with the home city of its first unit
					int nextUnitID = unit.NextUnitID;

					if (homeOwnerID == newPlayerID)
					{
						// Instruction address 0x0000:0x056c, size: 5
						this.parent.UnitManagement.F0_1866_0f10_DeleteUnit(playerID, i);

						// Instruction address 0x0000:0x0583, size: 5
						this.parent.MapManagement.F0_2aea_138c_SetCityOwner(unit.Position.X, unit.Position.Y, newPlayerID);

						int newUnitID = CreateUnitOnSquare(newPlayerID, unitType, unit);

						if (newUnitID != -1)
						{
							this.parent.GameData.Players[newPlayerID].Units[newUnitID].Status = unit.Status;
							this.parent.GameData.Players[newPlayerID].Units[newUnitID].ClearStatusFlags(UnitStatusEnum.Sentry);
							this.parent.GameData.Players[newPlayerID].Units[newUnitID].HomeCityID = unit.HomeCityID;
						}

						while (nextUnitID != -1 && nextUnitID != i)
						{
							Unit nextUnit = this.parent.GameData.Players[playerID].Units[nextUnitID];
							int newNextUnitID = nextUnit.NextUnitID;
							unitType = nextUnit.UnitType;

							// Instruction address 0x0000:0x061a, size: 5
							this.parent.UnitManagement.F0_1866_0f10_DeleteUnit(playerID, nextUnitID);

							// Instruction address 0x0000:0x063e, size: 5
							this.parent.MapManagement.F0_2aea_138c_SetCityOwner(unit.Position.X, unit.Position.Y, newPlayerID);

							// (the units aboard a ship are gone with the ship)
							if (unitType != UnitTypeEnum.None)
							{
								newUnitID = CreateUnitOnSquare(newPlayerID, unitType, unit);

								if (newUnitID != -1)
								{
									this.parent.GameData.Players[newPlayerID].Units[newUnitID].Status = unit.Status;
									this.parent.GameData.Players[newPlayerID].Units[newUnitID].ClearStatusFlags(UnitStatusEnum.Sentry);

									if (HomeCityOwner(playerID, nextUnit) != newPlayerID)
									{
										this.parent.GameData.Players[newPlayerID].Units[newUnitID].HomeCityID = unit.HomeCityID;
									}
								}
							}

							nextUnitID = newNextUnitID;
						}
					}
					else
					{
						while (nextUnitID != -1 && nextUnitID != i)
						{
							Unit nextUnit = this.parent.GameData.Players[playerID].Units[nextUnitID];

							if (HomeCityOwner(playerID, nextUnit) != homeOwnerID)
							{
								nextUnit.HomeCityID = unit.HomeCityID;
							}

							nextUnitID = nextUnit.NextUnitID;
						}
					}
				}
			}

			int remotestCityID = F15_0000_08ba_GetRemotestCity(newPlayerID);

			this.parent.GameData.Cities[remotestCityID].AddImprovement(ImprovementEnum.Palace);

			this.parent.GameData.Players[newPlayerID].XStart = (short)this.parent.GameData.Cities[remotestCityID].Position.X;

			if (playerID == this.parent.GameData.HumanPlayerID)
			{
				// Instruction address 0x0000:0x082f, size: 5
				this.parent.MapManagement.F0_2aea_0008_DrawVisibleMap(this.parent.GameData.HumanPlayerID, this.parent.Var_d4cc_MapViewX, this.parent.Var_d75e_MapViewY);
			}
			else
			{
				this.parent.GameData.Cities[oldMainCityID].PlayerID = -1;

				remotestCityID = F15_0000_08ba_GetRemotestCity(playerID);

				this.parent.GameData.Cities[remotestCityID].AddImprovement(ImprovementEnum.Palace);

				this.parent.GameData.Players[playerID].XStart = (short)this.parent.GameData.Cities[remotestCityID].Position.X;

				this.parent.GameData.Cities[oldMainCityID].PlayerID = (short)playerID;
			}

			return true;
		}

		/// <summary>
		/// The nation that has the unit's home city now (the unit's own nation when it has no home city)
		/// </summary>
		private int HomeCityOwner(int playerID, Unit unit) =>
			(unit.HomeCityID < 0) ? playerID : this.parent.GameData.Cities[unit.HomeCityID].PlayerID;

		/// <summary>
		/// Gives a nation a unit on the square where the old unit was, which may hold other units of that nation already
		/// </summary>
		private int CreateUnitOnSquare(int playerID, UnitTypeEnum unitType, Unit oldUnit)
		{
			// Instruction address 0x0000:0x04f1, size: 5
			this.parent.MapManagement.F0_2aea_1511_ActiveUnitSetFlag8(oldUnit.Position.X, oldUnit.Position.Y);

			// Instruction address 0x0000:0x050b, size: 5
			return this.parent.UnitManagement.F0_1866_0cf5_CreateUnit(playerID, unitType, oldUnit.Position.X, oldUnit.Position.Y);
		}

		/// <summary>
		/// Sets the new city owner
		/// </summary>
		/// <param name="cityID"></param>
		/// <param name="playerID"></param>
		public void F15_0000_087f_SetCityOwner(int cityID, int playerID)
		{
			//this.oCPU.Log.EnterBlock($"F15_0000_087f_TransferCityToAnotherPlayer({cityID}, {playerID})");

			// function body
			City city = this.parent.GameData.Cities[cityID];

			city.PlayerID = (short)playerID;

			// Instruction address 0x0000:0x08a1, size: 5
			this.parent.MapManagement.F0_2aea_138c_SetCityOwner(city.Position.X, city.Position.Y, playerID);

			this.parent.GameData.Players[playerID].TotalCitySize += city.ActualSize;
		}

		/// <summary>
		/// Gets the city that's most remotest from other cities (for the selected player)
		/// </summary>
		/// <param name="playerID"></param>
		/// <returns></returns>
		public int F15_0000_08ba_GetRemotestCity(int playerID)
		{
			//this.oCPU.Log.EnterBlock($"F15_0000_08ba({playerID})");

			// function body
			int selectedCity = -1;
			int minimumDistance = int.MaxValue;

			for (int i = 0; i < this.parent.GameData.Cities.Length; i++)
			{
				if (this.parent.GameData.Cities[i].PlayerID == playerID && this.parent.GameData.Cities[i].Status != CityStatusEnum.Invalid)
				{
					int distanceSum = 0;

					for (int j = 0; j < this.parent.GameData.Cities.Length; j++)
					{
						if (this.parent.GameData.Cities[j].PlayerID == playerID && this.parent.GameData.Cities[j].Status != CityStatusEnum.Invalid)
						{
							// Instruction address 0x0000:0x0905, size: 5
							distanceSum += this.parent.MapManagement.GetDistance(this.parent.GameData.Cities[i].Position, this.parent.GameData.Cities[j].Position);
						}
					}

					if (distanceSum < minimumDistance)
					{
						minimumDistance = distanceSum;
						selectedCity = i;
					}
				}
			}

			return selectedCity;
		}
	}
}
