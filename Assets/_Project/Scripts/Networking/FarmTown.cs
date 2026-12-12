using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace FarmLand.Empire.Networking
{
    public sealed class FarmTown
    {
        [JsonProperty("availableStaff")] public int AvailableStaff { get; private set; }
        [JsonProperty("sites")] public TownSite[] Sites { get; private set; }
        [JsonProperty("budget")] public CityBudget Budget { get; private set; }
        [JsonProperty("waitingForCityBudget")] public bool WaitingForCityBudget { get; private set; }

        [JsonProperty("buildings", Required = Required.Always)]
        public TownBuilding[] Buildings { get; private set; }

        [JsonProperty("housingCapacity", Required = Required.Always)]
        public int HousingCapacity { get; private set; }

        [JsonProperty("residents", Required = Required.Always)]
        public int Residents { get; private set; }

        [JsonProperty("cohorts")]
        public TownCohorts Cohorts { get; private set; }

        [JsonProperty("waitingHousingCapacity")]
        public int WaitingHousingCapacity { get; private set; }

        [JsonProperty("missingCityServices")] public string[] MissingCityServices { get; private set; }

        [JsonProperty("missingMoveInServices")]
        public string[] MissingMoveInServices { get; private set; }

        [JsonProperty("catalog", Required = Required.Always)]
        public Dictionary<string, TownBuildingOption> Catalog { get; private set; }

        [JsonProperty("capacities")] public TownServiceCounts Capacities { get; private set; }

        [JsonProperty("served")]
        public TownServiceCounts Served { get; private set; }

        [JsonProperty("utilityHousingCapacity")]
        public int? UtilityHousingCapacity { get; private set; }

        [JsonProperty("nextResidentAt")]
        public DateTimeOffset? NextResidentAt { get; private set; }

        [JsonProperty("wellbeing")]
        public int? Wellbeing { get; private set; }
    }

    public sealed class TownSite
    {
        [JsonProperty("site")] public string Site { get; private set; }
        [JsonProperty("zone")] public string Zone { get; private set; }
        [JsonProperty("district")] public string District { get; private set; }
        [JsonProperty("connected")] public bool Connected { get; private set; }
        [JsonProperty("occupiedBy")] public string OccupiedBy { get; private set; }
        [JsonProperty("baseZone")] public string BaseZone { get; private set; }
        [JsonProperty("rotation")] public int Rotation { get; private set; }
        [JsonProperty("bridgeOnly")] public bool BridgeOnly { get; private set; }
    }

    public sealed class CityBudget
    {
        [JsonProperty("period")] public string Period { get; private set; }
        [JsonProperty("paid")] public bool Paid { get; private set; }
        [JsonProperty("due")] public int Due { get; private set; }
    }

    public sealed class TownCohorts
    {
        [JsonProperty("cottage")]
        public int Cottage { get; private set; }

        [JsonProperty("apartment")] public int Apartment { get; private set; }

        [JsonProperty("rowhouse")]
        public int Rowhouse { get; private set; }
    }

    public sealed class TownServiceCounts
    {
        [JsonProperty("water", Required = Required.Always)]
        public int Water { get; private set; }

        [JsonProperty("power")]
        public int? Power { get; private set; }

        [JsonProperty("wastewater")]
        public int? Wastewater { get; private set; }

        [JsonProperty("jobs", Required = Required.Always)]
        public int Jobs { get; private set; }

        [JsonProperty("education", Required = Required.Always)]
        public int Education { get; private set; }

        [JsonProperty("recreation")]
        public int? Recreation { get; private set; }

        [JsonProperty("safety")] public int? Safety { get; private set; }
        [JsonProperty("retail")] public int? Retail { get; private set; }

        [JsonProperty("health", Required = Required.Always)]
        public int Health { get; private set; }
    }

    public sealed class TownBuilding
    {
        [JsonProperty("buildingId")] public string BuildingId { get; private set; }
        [JsonProperty("tier")] public int Tier { get; private set; } = 1;
        [JsonProperty("assignedStaff")] public int AssignedStaff { get; private set; }
        [JsonProperty("staffLimit")] public int StaffLimit { get; private set; }
        [JsonProperty("upgradePrice")] public int? UpgradePrice { get; private set; }
        [JsonProperty("kind", Required = Required.Always)]
        public string Kind { get; private set; }
    }

    public sealed class TownBuildingOption
    {
        [JsonProperty("zone")] public string Zone { get; private set; }
        [JsonProperty("requiresSite")] public bool RequiresSite { get; private set; }
        [JsonProperty("minimumResidents")] public int MinimumResidents { get; private set; }
        [JsonProperty("price", Required = Required.Always)]
        public int Price { get; private set; }

        [JsonProperty("limit", Required = Required.Always)]
        public int Limit { get; private set; }

        [JsonProperty("housing")]
        public int Housing { get; private set; }

        [JsonProperty("requires")]
        public string Requires { get; private set; }
    }
}
