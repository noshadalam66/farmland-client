using System;
using System.Collections;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Networking;

namespace FarmLand.Empire.Networking
{
    public sealed class FarmPlayerProfile
    {
        [JsonProperty("displayName", Required = Required.Always)]
        public string DisplayName { get; private set; }

        [JsonProperty("farmName", Required = Required.Always)]
        public string FarmName { get; private set; }

        [JsonProperty("progression")] public FarmProgression Progression { get; private set; }

        [JsonProperty("finance")] public FarmFinance Finance { get; private set; }

        [JsonProperty("industry")] public FarmIndustry Industry { get; private set; }

        [JsonProperty("revision", Required = Required.Always)]
        public int Revision { get; private set; }
    }

    public sealed class FarmState
    {
        [JsonProperty("revision", Required = Required.Always)]
        public int Revision { get; private set; }

        [JsonProperty("serverTime", Required = Required.Always)]
        public DateTimeOffset ServerTime { get; private set; }

        [JsonProperty("inventory", Required = Required.Always)]
        public FarmInventory Inventory { get; private set; }

        [JsonProperty("plot", Required = Required.AllowNull)]
        public FarmPlot Plot { get; private set; }

        [JsonProperty("wallet")]
        public FarmWallet Wallet { get; private set; }

        [JsonProperty("returnSummary")]
        public FarmReturnSummary ReturnSummary { get; private set; }

        [JsonProperty("irrigation")]
        public FarmIrrigation Irrigation { get; private set; }

        [JsonProperty("bulkFieldsEnabled")]
        public bool BulkFieldsEnabled { get; private set; }

        [JsonProperty("fieldQueueEnabled")]
        public bool FieldQueueEnabled { get; private set; }

        [JsonProperty("regionalWeather")] public FarmRegionalWeather RegionalWeather { get; private set; }
        [JsonProperty("coastal")] public FarmCoastalActivity Coastal { get; private set; }
        [JsonProperty("cropBiome")] public string CropBiome { get; private set; }
        [JsonProperty("cropBiomeGrowthPercent")] public System.Collections.Generic.Dictionary<string, int> CropBiomeGrowthPercent { get; private set; }

        [JsonProperty("cropGrowthMilliseconds")]
        public System.Collections.Generic.Dictionary<string, int> CropGrowthMilliseconds { get; private set; }

        [JsonProperty("tractor")]
        public FarmTractor Tractor { get; private set; }

        [JsonProperty("soil")]
        public FarmSoil Soil { get; private set; }

        [JsonProperty("farmhand")]
        public FarmhandOffer Farmhand { get; private set; }

        [JsonProperty("cropSeedPrices")]
        public System.Collections.Generic.Dictionary<string, int> CropSeedPrices { get; private set; }

        [JsonProperty("market")]
        public FarmMarket Market { get; private set; }

        [JsonProperty("starterParcel")]
        public FarmStarterParcel StarterParcel { get; private set; }

        [JsonProperty("expansion")]
        public FarmExpansion Expansion { get; private set; }

        [JsonProperty("livestock")]
        public FarmLivestock Livestock { get; private set; }

        [JsonProperty("mill")]
        public FarmMill Mill { get; private set; }

        [JsonProperty("bakery")]
        public FarmBakery Bakery { get; private set; }

        [JsonProperty("town")]
        public FarmTown Town { get; private set; }

        [JsonProperty("townOrders")]
        public FarmTownOrders TownOrders { get; private set; }
    }

    public sealed class FarmIrrigation
    {
        [JsonProperty("starter")] public bool Starter { get; private set; }
        [JsonProperty("expansion")] public bool Expansion { get; private set; }
        [JsonProperty("price")] public int Price { get; private set; }
    }

    public sealed class FarmReturnSummary
    {
        [JsonProperty("treatablePlots")] public int TreatablePlots { get; private set; }
        [JsonProperty("offlineExpenses")] public int OfflineExpenses { get; private set; }
        [JsonProperty("shellfish")] public bool Shellfish { get; private set; }
        [JsonProperty("factoryBatches")] public int FactoryBatches { get; private set; }
        [JsonProperty("crops")] public int Crops { get; private set; }
        [JsonProperty("animalProducts")] public int AnimalProducts { get; private set; }
        [JsonProperty("offspring")] public bool Offspring { get; private set; }
        [JsonProperty("flour")] public bool Flour { get; private set; }
        [JsonProperty("breadBatches")] public int BreadBatches { get; private set; }
        [JsonProperty("breadStorageFull")] public bool BreadStorageFull { get; private set; }
    }

    public sealed class FarmStarterParcel
    {
        [JsonProperty("owned", Required = Required.Always)]
        public bool Owned { get; private set; }

        [JsonProperty("price", Required = Required.Always)]
        public int Price { get; private set; }

        [JsonProperty("voucherBalance", Required = Required.Always)]
        public int VoucherBalance { get; private set; }
    }

    public sealed class FarmBakery
    {
        [JsonProperty("owned", Required = Required.Always)]
        public bool Owned { get; private set; }

        [JsonProperty("millOwned", Required = Required.Always)]
        public bool MillOwned { get; private set; }

        [JsonProperty("readyAt", Required = Required.AllowNull)]
        public DateTimeOffset? ReadyAt { get; private set; }

        [JsonProperty("queuedReadyAt")]
        public DateTimeOffset? QueuedReadyAt { get; private set; }

        [JsonProperty("price", Required = Required.Always)]
        public int Price { get; private set; }

        [JsonProperty("breadPrice", Required = Required.Always)]
        public int BreadPrice { get; private set; }

        [JsonProperty("durationSeconds", Required = Required.Always)]
        public int DurationSeconds { get; private set; }

        [JsonProperty("storageUpgraded", Required = Required.Always)]
        public bool StorageUpgraded { get; private set; }

        [JsonProperty("storagePrice", Required = Required.Always)]
        public int StoragePrice { get; private set; }

        [JsonProperty("breadCapacity", Required = Required.Always)]
        public int BreadCapacity { get; private set; }

        [JsonProperty("recipe", Required = Required.Always)]
        public BakeryRecipe Recipe { get; private set; }
    }

    public sealed class BakeryRecipe
    {
        [JsonProperty("flour", Required = Required.Always)]
        public int Flour { get; private set; }

        [JsonProperty("milk", Required = Required.Always)]
        public int Milk { get; private set; }

        [JsonProperty("eggs", Required = Required.Always)]
        public int Eggs { get; private set; }
    }

    public sealed class FarmMill
    {
        [JsonProperty("owned", Required = Required.Always)]
        public bool Owned { get; private set; }

        [JsonProperty("price", Required = Required.Always)]
        public int Price { get; private set; }

        [JsonProperty("readyAt", Required = Required.AllowNull)]
        public DateTimeOffset? ReadyAt { get; private set; }

        [JsonProperty("wheatPerBatch", Required = Required.Always)]
        public int WheatPerBatch { get; private set; }

        [JsonProperty("flourPrice", Required = Required.Always)]
        public int FlourPrice { get; private set; }
    }

    public sealed class FarmProgression
    {
        [JsonProperty("prestige")] public int Prestige { get; private set; }
        [JsonProperty("prestigeAt")] public long PrestigeAt { get; private set; }
        [JsonProperty("canPrestige")] public bool CanPrestige { get; private set; }
        [JsonProperty("unlocks")] public FarmUnlock[] Unlocks { get; private set; }
        [JsonProperty("daily")] public FarmSeason Daily { get; private set; }
        [JsonProperty("weekly")] public FarmSeason Weekly { get; private set; }
        [JsonProperty("season")] public FarmSeason Season { get; private set; }
        [JsonProperty("level")] public int Level { get; private set; }
        [JsonProperty("title")] public string Title { get; private set; }
        [JsonProperty("xp")] public long XP { get; private set; }
        [JsonProperty("levelStart")] public int LevelStart { get; private set; }
        [JsonProperty("nextLevelAt")] public int? NextLevelAt { get; private set; }
        [JsonProperty("achievements")] public FarmAchievement[] Achievements { get; private set; }
    }

    public sealed class FarmUnlock
    {
        [JsonProperty("key")] public string Key { get; private set; }
        [JsonProperty("name")] public string Name { get; private set; }
        [JsonProperty("level")] public int Level { get; private set; }
        [JsonProperty("unlocked")] public bool Unlocked { get; private set; }
    }

    public sealed class FarmSeason
    {
        [JsonProperty("end")] public string End { get; private set; }
        [JsonProperty("reward")] public int Reward { get; private set; }
        [JsonProperty("claimed")] public bool Claimed { get; private set; }
        [JsonProperty("canClaim")] public bool CanClaim { get; private set; }
        [JsonProperty("goals")] public FarmAchievement[] Goals { get; private set; }
    }

    public sealed class FarmAchievement
    {
        [JsonProperty("key")] public string Key { get; private set; }
        [JsonProperty("name")] public string Name { get; private set; }
        [JsonProperty("progress")] public int Progress { get; private set; }
        [JsonProperty("target")] public int Target { get; private set; }
        [JsonProperty("completed")] public bool Completed { get; private set; }
    }

    public sealed class FarmFinance
    {
        [JsonProperty("periodStart")] public string PeriodStart { get; private set; }
        [JsonProperty("periodEnd")] public string PeriodEnd { get; private set; }
        [JsonProperty("revenue")] public long Revenue { get; private set; }
        [JsonProperty("expenses")] public long Expenses { get; private set; }
        [JsonProperty("refunds")] public long Refunds { get; private set; }
        [JsonProperty("netProfit")] public long NetProfit { get; private set; }
        [JsonProperty("cashFlow")] public long CashFlow { get; private set; }
        [JsonProperty("inventoryValue")] public long InventoryValue { get; private set; }
        [JsonProperty("openContracts")] public int OpenContracts { get; private set; }
        [JsonProperty("openContractValue")] public long OpenContractValue { get; private set; }
    }

    public sealed class FarmIndustry
    {
        [JsonProperty("owned")] public string[] Owned { get; private set; }
        [JsonProperty("services")] public string[] Services { get; private set; }
        [JsonProperty("serviceOffers")] public System.Collections.Generic.Dictionary<string, FactoryOffer> ServiceOffers { get; private set; }
        [JsonProperty("status")] public System.Collections.Generic.Dictionary<string, FactoryStatus> Status { get; private set; }
        [JsonProperty("inputs")] public System.Collections.Generic.Dictionary<string, int> Inputs { get; private set; }
        [JsonProperty("boostPrice")] public int BoostPrice { get; private set; }
        [JsonProperty("maintenancePrice")] public int MaintenancePrice { get; private set; }
        [JsonProperty("upgradePrice")] public int UpgradePrice { get; private set; }
        [JsonProperty("wearLimit")] public int WearLimit { get; private set; }
        [JsonProperty("meatProcessorOwned")] public bool MeatProcessorOwned { get; private set; }
        [JsonProperty("batches")] public FactoryBatch[] Batches { get; private set; }
        [JsonProperty("freshness")] public System.Collections.Generic.Dictionary<string, DateTimeOffset> Freshness { get; private set; }
        [JsonProperty("stock")] public System.Collections.Generic.Dictionary<string, int> Stock { get; private set; }
        [JsonProperty("factories")] public System.Collections.Generic.Dictionary<string, FactoryOffer> Factories { get; private set; }
        [JsonProperty("recipes")] public System.Collections.Generic.Dictionary<string, FactoryRecipe> Recipes { get; private set; }
        [JsonProperty("prices")] public System.Collections.Generic.Dictionary<string, int> Prices { get; private set; }
        [JsonProperty("queueLimit")] public int QueueLimit { get; private set; }
        [JsonProperty("stockLimit")] public int StockLimit { get; private set; }
        [JsonProperty("unlocked")] public bool Unlocked { get; private set; }
    }

    public sealed class FactoryStatus
    {
        [JsonProperty("tier")] public int Tier { get; private set; }
        [JsonProperty("wear")] public int Wear { get; private set; }
    }

    public sealed class FactoryOffer
    {
        [JsonProperty("requires")] public string[] Requires { get; private set; }
        [JsonProperty("name")] public string Name { get; private set; }
        [JsonProperty("price")] public int Price { get; private set; }
    }

    public sealed class FactoryRecipe
    {
        [JsonProperty("factory")] public string Factory { get; private set; }
        [JsonProperty("name")] public string Name { get; private set; }
        [JsonProperty("inputs")] public System.Collections.Generic.Dictionary<string, int> Inputs { get; private set; }
        [JsonProperty("outputs")] public System.Collections.Generic.Dictionary<string, int> Outputs { get; private set; }
        [JsonProperty("seconds")] public int Seconds { get; private set; }
        [JsonProperty("operatingCost")] public int OperatingCost { get; private set; }
    }

    public sealed class FactoryBatch
    {
        [JsonProperty("pausedAt")] public DateTimeOffset? PausedAt { get; private set; }
        [JsonProperty("boosted")] public bool Boosted { get; private set; }
        [JsonProperty("startsAt")] public DateTimeOffset? StartsAt { get; private set; }
        [JsonProperty("quality")] public string Quality { get; private set; }
        [JsonProperty("factory")] public string Factory { get; private set; }
        [JsonProperty("readyAt")] public DateTimeOffset ReadyAt { get; private set; }
    }

    public sealed class FarmLivestock
    {
        [JsonProperty("animals", Required = Required.Always)]
        public FarmAnimal[] Animals { get; private set; }

        [JsonProperty("prices", Required = Required.Always)]
        public System.Collections.Generic.Dictionary<string, int> Prices { get; private set; }

        [JsonProperty("capacity", Required = Required.Always)]
        public int Capacity { get; private set; }

        [JsonProperty("processedAnimals")] public FarmAnimal[] ProcessedAnimals { get; private set; }
        [JsonProperty("processor")] public FarmMeatProcessor Processor { get; private set; }

        [JsonProperty("housing")]
        public System.Collections.Generic.Dictionary<string, AnimalHousing> Housing { get; private set; }

        [JsonProperty("hatchery")]
        public FarmHatchery Hatchery { get; private set; }

        [JsonProperty("treatmentPrice")]
        public int TreatmentPrice { get; private set; }

        [JsonProperty("productPrices")]
        public System.Collections.Generic.Dictionary<string, int> ProductPrices { get; private set; }

        [JsonProperty("breeding")]
        public FarmBreeding Breeding { get; private set; }
    }

    public sealed class FarmMeatProcessor
    {
        [JsonProperty("owned")] public bool Owned { get; private set; }
        [JsonProperty("price")] public int Price { get; private set; }
        [JsonProperty("yields")] public System.Collections.Generic.Dictionary<string, int> Yields { get; private set; }
    }

    public sealed class AnimalTraits
    {
        [JsonProperty("yield")] public int Yield { get; private set; }
        [JsonProperty("growth")] public int Growth { get; private set; }
        [JsonProperty("resistance")] public int Resistance { get; private set; }
        [JsonProperty("temperament")] public int Temperament { get; private set; }
    }

    public sealed class AnimalHousing
    {
        [JsonProperty("name")] public string Name { get; private set; }
        [JsonProperty("capacity")] public int Capacity { get; private set; }
    }

    public sealed class FarmHatchery
    {
        [JsonProperty("owned")] public bool Owned { get; private set; }
        [JsonProperty("price")] public int Price { get; private set; }
        [JsonProperty("feed")] public int Feed { get; private set; }
        [JsonProperty("feedLimit")] public int FeedLimit { get; private set; }
    }

    public sealed class FarmBreeding
    {
        [JsonProperty("readyAt", Required = Required.Always)]
        public DateTimeOffset ReadyAt { get; private set; }

        [JsonProperty("motherId", Required = Required.Always)]
        public Guid MotherId { get; private set; }

        [JsonProperty("fatherId", Required = Required.Always)]
        public Guid FatherId { get; private set; }
    }

    public sealed class FarmAnimal
    {
        [JsonProperty("animalId", Required = Required.Always)]
        public Guid AnimalId { get; private set; }

        [JsonProperty("species", Required = Required.Always)]
        public string Species { get; private set; }

        [JsonProperty("productReadyAt")]
        public DateTimeOffset? ProductReadyAt { get; private set; }

        [JsonProperty("watered")]
        public bool Watered { get; private set; }

        [JsonProperty("health")]
        public int? Health { get; private set; }

        [JsonProperty("bornAt")] public DateTimeOffset? BornAt { get; private set; }
        [JsonProperty("purchasePrice")] public int? PurchasePrice { get; private set; }
        [JsonProperty("automatedCycle")] public bool AutomatedCycle { get; private set; }

        [JsonProperty("processedAt")] public DateTimeOffset? ProcessedAt { get; private set; }
        [JsonProperty("traits")] public AnimalTraits Traits { get; private set; }

        [JsonProperty("producedUnits")]
        public int ProducedUnits { get; private set; }

        [JsonProperty("productionTrait")]
        public int ProductionTrait { get; private set; }

        [JsonProperty("sex")]
        public string Sex { get; private set; }

        [JsonProperty("motherId")]
        public Guid? MotherId { get; private set; }

        [JsonProperty("fatherId")]
        public Guid? FatherId { get; private set; }

        [JsonProperty("matureAt")]
        public DateTimeOffset? MatureAt { get; private set; }
    }

    public sealed class FarmExpansion
    {
        [JsonProperty("owned", Required = Required.Always)]
        public bool Owned { get; private set; }

        [JsonProperty("price", Required = Required.Always)]
        public int Price { get; private set; }

        [JsonProperty("plot", Required = Required.AllowNull)]
        public FarmPlot Plot { get; private set; }
    }

    public sealed class FarmWallet
    {
        [JsonProperty("coins", Required = Required.Always)]
        public int Coins { get; private set; }
    }

    public sealed class FarmCropSaleDay
    {
        [JsonProperty("day")] public string Day { get; private set; }
        [JsonProperty("crop")] public string Crop { get; private set; }
        [JsonProperty("units")] public long Units { get; private set; }
        [JsonProperty("revenue")] public long Revenue { get; private set; }
    }

    public sealed class FarmMarket
    {
        [JsonProperty("history")] public FarmCropSaleDay[] History { get; private set; }
        [JsonProperty("sellPrices", Required = Required.Always)]
        public FarmInventory SellPrices { get; private set; }

        [JsonProperty("nextSalePrices")]
        public FarmInventory NextSalePrices { get; private set; }
    }

    public sealed class FarmInventory
    {
        internal static readonly string[] CropCodes =
            { "wheat", "corn", "rice", "vegetables", "potato", "barley", "soybean", "cotton", "sugarcane", "fruit" };

        [JsonExtensionData]
        private System.Collections.Generic.IDictionary<string, JToken> extraStock;

        [JsonProperty("wheat", Required = Required.Always)]
        public int Wheat { get; private set; }

        [JsonProperty("corn")]
        public int? Corn { get; private set; }

        [JsonProperty("rice")]
        public int? Rice { get; private set; }

        [JsonProperty("milk")]
        public int? Milk { get; private set; }

        [JsonProperty("eggs")]
        public int? Eggs { get; private set; }

        [JsonProperty("flour")]
        public int? Flour { get; private set; }

        [JsonProperty("bread")]
        public int? Bread { get; private set; }

        public bool HasCropVariety => Corn.HasValue && Rice.HasValue;

        public int Count(string crop) => crop switch
        {
            "wheat" => Wheat,
            "corn" => Corn ?? 0,
            "rice" => Rice ?? 0,
            "milk" => Milk ?? 0,
            "eggs" => Eggs ?? 0,
            "flour" => Flour ?? 0,
            "bread" => Bread ?? 0,
            _ => extraStock != null && extraStock.TryGetValue(crop, out var amount) && amount.Type == JTokenType.Integer
                ? amount.Value<int>() : 0,
        };
    }

    public sealed class FarmhandOffer
    {
        [JsonProperty("unlocked")]
        public bool Unlocked { get; private set; }

        [JsonProperty("price")]
        public int Price { get; private set; }

        [JsonProperty("maxSeconds")]
        public int MaxSeconds { get; private set; }
    }

    public sealed class FarmTractor
    {
        [JsonProperty("owned")]
        public bool Owned { get; private set; }

        [JsonProperty("unlocked")]
        public bool Unlocked { get; private set; }

        [JsonProperty("price")]
        public int Price { get; private set; }

        [JsonProperty("reductionPercent")]
        public int ReductionPercent { get; private set; }
    }

    public sealed class FarmSoil
    {
        [JsonProperty("starter")]
        public int Starter { get; private set; }

        [JsonProperty("expansion")]
        public int? Expansion { get; private set; }
    }

    public sealed class FieldCondition
    {
        [JsonProperty("season")]
        public string Season { get; private set; }

        [JsonProperty("stage")]
        public string Stage { get; private set; }

        [JsonProperty("nutrients")]
        public int Nutrients { get; private set; }

        [JsonProperty("health")]
        public int Health { get; private set; }

        [JsonProperty("quality")]
        public string Quality { get; private set; }

        [JsonProperty("pestActive")]
        public bool PestActive { get; private set; }
    }

    public sealed class FarmPlot
    {
        [JsonProperty("crop")]
        public string Crop { get; private set; } = "wheat";

        [JsonProperty("rotated")]
        public bool Rotated { get; private set; }

        [JsonProperty("queuedCrop")]
        public string QueuedCrop { get; private set; }

        [JsonProperty("condition")]
        public FieldCondition Condition { get; private set; }

        [JsonProperty("farmhandUsed")]
        public bool FarmhandUsed { get; private set; }

        [JsonProperty("reservedSeedCoins")]
        public int ReservedSeedCoins { get; private set; }

        [JsonProperty("plantedAt", Required = Required.Always)]
        public DateTimeOffset PlantedAt { get; private set; }

        [JsonProperty("readyAt", Required = Required.Always)]
        public DateTimeOffset ReadyAt { get; private set; }

        [JsonProperty("watered")]
        public bool Watered { get; private set; }

        [JsonProperty("fertilized")]
        public bool Fertilized { get; private set; }

        [JsonProperty("expectedYield")]
        public int ExpectedYield { get; private set; } = 1;
    }

    public sealed class FarmRegionalWeather
    {
        [JsonProperty("condition")] public string Condition { get; private set; }
        [JsonProperty("growthPercent")] public int GrowthPercent { get; private set; }
        [JsonProperty("changesAt")] public DateTimeOffset ChangesAt { get; private set; }
    }

    public sealed class FarmCoastalActivity
    {
        [JsonProperty("unlocked")] public bool Unlocked { get; private set; }
        [JsonProperty("storm")] public bool Storm { get; private set; }
        [JsonProperty("fishedToday")] public bool FishedToday { get; private set; }
        [JsonProperty("fishingIncome")] public int FishingIncome { get; private set; }
        [JsonProperty("shellfishOwned")] public bool ShellfishOwned { get; private set; }
        [JsonProperty("shellfishReadyAt")] public DateTimeOffset? ShellfishReadyAt { get; private set; }
        [JsonProperty("shellfishBuildPrice")] public int ShellfishBuildPrice { get; private set; }
        [JsonProperty("shellfishSeedPrice")] public int ShellfishSeedPrice { get; private set; }
        [JsonProperty("shellfishIncome")] public int ShellfishIncome { get; private set; }
    }

    public sealed class FarmCommand
    {
        private FarmCommand(string action, int expectedRevision, string crop = null, string plotId = null, string species = null, Guid? animalId = null, Guid? partnerId = null, string building = null, string orderKey = null, string orderDate = null, string parcelCode = null, string industryCode = null, string townSite = null, string townBuildingId = null, string townZone = null, int? townRotation = null)
        {
            if (expectedRevision < 0)
                throw new ArgumentOutOfRangeException(nameof(expectedRevision));

            Action = action;
            Crop = crop;
            PlotId = plotId;
            Species = species;
            AnimalId = animalId;
            PartnerId = partnerId;
            Building = building;
            OrderKey = orderKey;
            OrderDate = orderDate;
            ParcelCode = parcelCode;
            IndustryCode = industryCode;
            TownSite = townSite;
            TownBuildingId = townBuildingId;
            TownZone = townZone;
            TownRotation = townRotation;
            ExpectedRevision = expectedRevision;
            CommandId = Guid.NewGuid();
        }

        [JsonProperty("commandId")]
        public Guid CommandId { get; }

        [JsonProperty("expectedRevision")]
        public int ExpectedRevision { get; }

        [JsonProperty("action")]
        public string Action { get; }

        [JsonProperty("crop", NullValueHandling = NullValueHandling.Ignore)]
        public string Crop { get; }

        [JsonProperty("plotId", NullValueHandling = NullValueHandling.Ignore)]
        public string PlotId { get; }

        public static FarmCommand Plant(int revision, string crop = null, bool expansion = false)
        {
            if (crop != null && Array.IndexOf(FarmInventory.CropCodes, crop) < 0)
                throw new ArgumentOutOfRangeException(nameof(crop));

            return new FarmCommand("plant", revision, crop, expansion ? "expansion" : null);
        }
        public static FarmCommand Harvest(int revision, bool expansion = false) =>
            new FarmCommand("harvest", revision, plotId: expansion ? "expansion" : null);

        public static FarmCommand WorkBothPlots(int revision, string crop) =>
            new FarmCommand(crop == null ? "harvest_both" : "plant_both", revision, crop);

        public static FarmCommand SetCropQueue(int revision, string crop, bool expansion) =>
            new FarmCommand(crop == null ? "clear_crop_queue" : "queue_crop", revision,
                crop, plotId: expansion ? "expansion" : null);

        public static FarmCommand InstallIrrigation(int revision, bool expansion) =>
            new FarmCommand("install_irrigation", revision, plotId: expansion ? "expansion" : null);

        public static FarmCommand HireFarmhand(int revision, bool expansion) =>
            new FarmCommand("hire_farmhand", revision, plotId: expansion ? "expansion" : null);

        public static FarmCommand BuyTractor(int revision) =>
            new FarmCommand("buy_tractor", revision);

        public static FarmCommand TreatPests(int revision, bool expansion) =>
            new FarmCommand("treat_pests", revision, plotId: expansion ? "expansion" : null);

        public static FarmCommand TendCrop(int revision, bool water, bool expansion) =>
            new FarmCommand(water ? "water" : "fertilize", revision, plotId: expansion ? "expansion" : null);

        [JsonProperty("parcelCode", NullValueHandling = NullValueHandling.Ignore)]
        public string ParcelCode { get; }

        [JsonProperty("industryCode", NullValueHandling = NullValueHandling.Ignore)]
        public string IndustryCode { get; }

        [JsonProperty("townSite", NullValueHandling = NullValueHandling.Ignore)]
        public string TownSite { get; }

        [JsonProperty("townBuildingId", NullValueHandling = NullValueHandling.Ignore)]
        public string TownBuildingId { get; }

        public static FarmCommand ChangeTownStaff(int revision, string buildingId, bool assign) =>
            new FarmCommand(assign ? "assign_town_staff" : "release_town_staff", revision, townBuildingId: buildingId);

        public static FarmCommand UpgradeTownService(int revision, string buildingId) =>
            new FarmCommand("upgrade_town_service", revision, townBuildingId: buildingId);

        public static FarmCommand PayCityServices(int revision) => new FarmCommand("pay_city_services", revision);

        public static FarmCommand FactoryAction(int revision, string action, string code) =>
            new FarmCommand(action, revision, industryCode: code);

        public static FarmCommand BuyWorldParcel(int revision, string parcelCode) =>
            new FarmCommand("buy_world_parcel", revision, parcelCode: parcelCode);

        public static FarmCommand ClaimRecurringQuest(int revision, bool weekly) =>
            new FarmCommand(weekly ? "claim_weekly_quest" : "claim_daily_quest", revision);

        public static FarmCommand ClaimSeason(int revision) => new FarmCommand("claim_season", revision);
        public static FarmCommand ClaimPrestige(int revision) => new FarmCommand("claim_prestige", revision);

        public static FarmCommand BuyStarterParcel(int revision) => new FarmCommand("buy_starter_parcel", revision);

        public static FarmCommand BuyParcel(int revision) => new FarmCommand("buy_parcel", revision);

        public static FarmCommand BuyBakery(int revision) => new FarmCommand("buy_bakery", revision);
        public static FarmCommand StartBaking(int revision) => new FarmCommand("start_baking", revision);
        public static FarmCommand QueueBaking(int revision) => new FarmCommand("queue_baking", revision);
        public static FarmCommand CollectBread(int revision) => new FarmCommand("collect_bread", revision);
        public static FarmCommand UpgradeBakeryStorage(int revision) => new FarmCommand("upgrade_bakery_storage", revision);
        public static FarmCommand SellBread(int revision) => new FarmCommand("sell_bread", revision);

        public static FarmCommand BuyMill(int revision) => new FarmCommand("buy_mill", revision);
        public static FarmCommand StartMilling(int revision) => new FarmCommand("start_milling", revision);
        public static FarmCommand CollectFlour(int revision) => new FarmCommand("collect_flour", revision);
        public static FarmCommand SellAnimalProduct(int revision, bool milk) =>
            new FarmCommand(milk ? "sell_milk" : "sell_eggs", revision);
        public static FarmCommand TreatAnimal(int revision, Guid animalId) =>
            new FarmCommand("treat_animal", revision, animalId: animalId);

        public static FarmCommand BuildHatchery(int revision) => new FarmCommand("build_hatchery", revision);
        public static FarmCommand QueuePoultryFeed(int revision) => new FarmCommand("queue_poultry_feed", revision);

        public static FarmCommand BuildMeatProcessor(int revision) => new FarmCommand("build_meat_processor", revision);
        public static FarmCommand ProcessAnimal(int revision, Guid animalId) =>
            new FarmCommand("process_animal", revision, animalId: animalId);
        public static FarmCommand SellMeat(int revision) => new FarmCommand("sell_meat", revision);

        public static FarmCommand SellWool(int revision) => new FarmCommand("sell_wool", revision);
        public static FarmCommand SellFlour(int revision) => new FarmCommand("sell_flour", revision);

        [JsonProperty("species", NullValueHandling = NullValueHandling.Ignore)]
        public string Species { get; }

        [JsonProperty("animalId", NullValueHandling = NullValueHandling.Ignore)]
        public Guid? AnimalId { get; }

        [JsonProperty("partnerId", NullValueHandling = NullValueHandling.Ignore)]
        public Guid? PartnerId { get; }

        public static FarmCommand StartBreeding(int revision, Guid first, Guid second) =>
            new FarmCommand("start_breeding", revision, animalId: first, partnerId: second);

        public static FarmCommand CollectOffspring(int revision) => new FarmCommand("collect_offspring", revision);

        [JsonProperty("building", NullValueHandling = NullValueHandling.Ignore)]
        public string Building { get; }

        [JsonProperty("orderKey", NullValueHandling = NullValueHandling.Ignore)]
        public string OrderKey { get; }

        [JsonProperty("orderDate", NullValueHandling = NullValueHandling.Ignore)]
        public string OrderDate { get; }

        public static FarmCommand FulfilTownOrder(int revision, string key, string date) =>
            new FarmCommand("fulfil_town_order", revision, orderKey: key, orderDate: date);

        public static FarmCommand CancelTownOrder(int revision, string key, string date) =>
            new FarmCommand("cancel_town_order", revision, orderKey: key, orderDate: date);

        [JsonProperty("townZone", NullValueHandling = NullValueHandling.Ignore)]
        public string TownZone { get; }

        [JsonProperty("townRotation", NullValueHandling = NullValueHandling.Ignore)]
        public int? TownRotation { get; }

        public static FarmCommand FishCoast(int revision) => new FarmCommand("fish_coast", revision);
        public static FarmCommand BuildShellfishFarm(int revision) => new FarmCommand("build_shellfish_farm", revision);
        public static FarmCommand SeedShellfish(int revision) => new FarmCommand("seed_shellfish", revision);
        public static FarmCommand HarvestShellfish(int revision) => new FarmCommand("harvest_shellfish", revision);

        public static FarmCommand ZoneTownSite(int revision, string site, string zone) =>
            new FarmCommand("zone_town_site", revision, townSite: site, townZone: zone);

        public static FarmCommand BuildTown(int revision, string building, string site = null, int rotation = 0)
        {
            if (string.IsNullOrWhiteSpace(building))
                throw new ArgumentException("A building kind is required.", nameof(building));
            return new FarmCommand("build_town", revision, building: building, townSite: site, townRotation: site != null && rotation != 0 ? rotation : (int?)null);
        }

        public static FarmCommand BuyAnimal(int revision, string species)
        {
            if (species != "goat" && species != "chicken")
                throw new ArgumentOutOfRangeException(nameof(species));

            return new FarmCommand("buy_animal", revision, species: species);
        }

        public static FarmCommand WaterAnimal(int revision, Guid animalId) =>
            new FarmCommand("water_animal", revision, animalId: animalId);

        public static FarmCommand CareForAnimal(int revision, Guid animalId, bool collect) =>
            new FarmCommand(collect ? "collect_animal" : "feed_animal", revision, animalId: animalId);

        public static FarmCommand Sell(int revision, string crop)
        {
            if (Array.IndexOf(FarmInventory.CropCodes, crop) < 0)
                throw new ArgumentOutOfRangeException(nameof(crop));

            return new FarmCommand("sell", revision, crop);
        }
    }

    public sealed class FarmResult
    {
        internal FarmResult(long statusCode, FarmState state, string code)
        {
            StatusCode = statusCode;
            State = state;
            Code = code;
        }

        public long StatusCode { get; }
        public FarmState State { get; }
        public string Code { get; }
        public string SupportReference { get; internal set; }
        public bool Succeeded => StatusCode == 200 && State != null;
    }

    public sealed class StarterFarmApi
    {
        private readonly string baseUrl;

        public StarterFarmApi(Uri apiOrigin)
        {
            if (apiOrigin == null || !apiOrigin.IsAbsoluteUri)
                throw new ArgumentException("An absolute API origin is required.", nameof(apiOrigin));

            bool supportedScheme = apiOrigin.Scheme == Uri.UriSchemeHttps ||
                                   (apiOrigin.Scheme == Uri.UriSchemeHttp && apiOrigin.IsLoopback);
            if (!supportedScheme || apiOrigin.UserInfo.Length != 0 || apiOrigin.PathAndQuery != "/" ||
                apiOrigin.Fragment.Length != 0)
                throw new ArgumentException("Use an HTTPS origin or a loopback HTTP origin for local development.", nameof(apiOrigin));

            baseUrl = apiOrigin.GetLeftPart(UriPartial.Authority);
        }

        public IEnumerator Load(string idToken, Action<FarmResult> complete)
        {
            return Send(UnityWebRequest.kHttpVerbGET, "/v1/farm", idToken, null, complete);
        }

        public IEnumerator Submit(FarmCommand command, string idToken, Action<FarmResult> complete)
        {
            if (command == null)
                throw new ArgumentNullException(nameof(command));

            return Send(UnityWebRequest.kHttpVerbPOST, "/v1/farm/commands", idToken,
                JsonConvert.SerializeObject(command), complete);
        }

        public IEnumerator ReportUsage(string token, string platform, string eventName)
        {
            var data = new JObject { ["event"] = eventName, ["platform"] = platform };
            return SendRequest(UnityWebRequest.kHttpVerbPOST, "/v1/analytics", token,
                data.ToString(Formatting.None), _ => { });
        }

        public IEnumerator LoadProfile(string token, Action<long, FarmPlayerProfile> complete) =>
            SendProfile(UnityWebRequest.kHttpVerbGET, token, null, complete);

        public IEnumerator SaveProfile(string token, string displayName, string farmName, int expectedRevision,
            Action<long, FarmPlayerProfile> complete) =>
            SendProfile(UnityWebRequest.kHttpVerbPUT, token,
                new JObject
                {
                    ["displayName"] = displayName,
                    ["farmName"] = farmName,
                    ["expectedRevision"] = expectedRevision,
                }.ToString(Formatting.None), complete);

        private IEnumerator SendProfile(string method, string token, string body, Action<long, FarmPlayerProfile> complete)
        {
            return SendRequest(method, "/v1/profile", token, body, request =>
            {
                FarmPlayerProfile profile = null;
                if (request.responseCode == 200 || request.responseCode == 409)
                {
                    try { profile = JsonConvert.DeserializeObject<FarmPlayerProfile>(request.downloadHandler.text); }
                    catch (JsonException) { }
                }
                complete(request.responseCode, profile);
            });
        }

        public IEnumerator LoadHarvestLeaderboard(string idToken, Action<long, HarvestLeaderboard> complete, string category = null, string period = null, string date = null, bool regional = false)
        {
            string route = category == null ? "/v1/leaderboard/harvests"
                : "/v1/leaderboard/empires/" + Uri.EscapeDataString(category);
            if (category != null && period != null) route += "?period=" + Uri.EscapeDataString(period);
            if (category != null && period != null && date != null) route += "&date=" + Uri.EscapeDataString(date);
            if (category != null && regional) route += (period == null ? "?" : "&") + "scope=region";
            return SendRequest(UnityWebRequest.kHttpVerbGET, route, idToken, null, request =>
            {
                HarvestLeaderboard board = null;
                if (request.result == UnityWebRequest.Result.Success && request.responseCode == 200)
                {
                    try { board = JsonConvert.DeserializeObject<HarvestLeaderboard>(request.downloadHandler.text); }
                    catch (JsonException) { }
                }
                complete(request.responseCode, board);
            });
        }

        public IEnumerator ReportLeaderboardScore(string idToken, string publicId, string category, Action<long> complete)
        {
            string body = JsonConvert.SerializeObject(new { publicId, category });
            return SendRequest(UnityWebRequest.kHttpVerbPOST, "/v1/leaderboard/reports", idToken, body,
                request => complete(request.responseCode));
        }

        public IEnumerator DeleteAccount(string idToken, Action<long> complete) =>
            SendRequest(UnityWebRequest.kHttpVerbPOST, "/v1/account/delete", idToken, "{\"confirm\":true}",
                request => complete(request.responseCode));

        public IEnumerator SetLeaderboardVisibility(string idToken, bool enabled, Action<long> complete)
        {
            string body = enabled ? "{\"enabled\":true}" : "{\"enabled\":false}";
            return SendRequest(UnityWebRequest.kHttpVerbPUT, "/v1/leaderboard/preferences", idToken, body,
                request => complete(request.responseCode));
        }

        private IEnumerator Send(string method, string path, string idToken, string body, Action<FarmResult> complete)
        {
            if (complete == null) throw new ArgumentNullException(nameof(complete));
            return SendRequest(method, path, idToken, body, request =>
            {
                FarmResult result = ReadResult(request);
                if (Guid.TryParseExact(request.GetResponseHeader("X-Request-Id"), "D", out Guid reference))
                    result.SupportReference = reference.ToString("D");
                complete(result);
            });
        }

        private IEnumerator SendRequest(string method, string path, string idToken, string body,
            Action<UnityWebRequest> complete)
        {
            if (string.IsNullOrWhiteSpace(idToken))
                throw new ArgumentException("A Firebase ID token is required.", nameof(idToken));
            if (complete == null)
                throw new ArgumentNullException(nameof(complete));

            using var request = new UnityWebRequest(baseUrl + path, method)
            {
                downloadHandler = new DownloadHandlerBuffer(),
                redirectLimit = 0,
                timeout = 15,
            };
            request.SetRequestHeader("Authorization", "Bearer " + idToken);
            if (body != null)
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                request.SetRequestHeader("Content-Type", "application/json");
            }

            yield return request.SendWebRequest();
            complete(request);
        }

        private static FarmResult ReadResult(UnityWebRequest request)
        {
            long status = request.responseCode;
            if (request.result == UnityWebRequest.Result.ConnectionError ||
                request.result == UnityWebRequest.Result.DataProcessingError)
                return new FarmResult(status, null, "transport_error");

            try
            {
                if (status == 200)
                {
                    FarmState state = JsonConvert.DeserializeObject<FarmState>(request.downloadHandler.text);
                    return new FarmResult(status, state, state == null ? "invalid_response" : null);
                }

                if (status == 409)
                {
                    var conflict = JsonConvert.DeserializeObject<ConflictResponse>(request.downloadHandler.text);
                    return conflict == null
                        ? new FarmResult(status, null, "invalid_response")
                        : new FarmResult(status, conflict.State, conflict.Code);
                }
            }
            catch (JsonException)
            {
                return new FarmResult(status, null, "invalid_response");
            }

            return new FarmResult(status, null, status == 401 ? "unauthorized" : "request_failed");
        }

        private sealed class ConflictResponse
        {
            [JsonProperty("code", Required = Required.Always)]
            public string Code { get; private set; }

            [JsonProperty("state", Required = Required.Always)]
            public FarmState State { get; private set; }
        }
    }
}
