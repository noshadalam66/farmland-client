using Newtonsoft.Json;

namespace FarmLand.Empire.Networking
{
    public sealed class HarvestLeaderboard
    {
        [JsonProperty("scope")] public string Scope { get; private set; }
        [JsonProperty("regionId")] public string RegionId { get; private set; }
        [JsonProperty("category")] public string Category { get; private set; }

        [JsonProperty("breakdown")] public ScoreComponent[] Breakdown { get; private set; }

        [JsonProperty("snapshotDay")] public string SnapshotDay { get; private set; }

        [JsonProperty("enabled", Required = Required.Always)]
        public bool Enabled { get; private set; }

        [JsonProperty("entries", Required = Required.Always)]
        public HarvestRank[] Entries { get; private set; }

        [JsonProperty("yourRank", Required = Required.AllowNull)]
        public HarvestRank YourRank { get; private set; }
    }

    public sealed class ScoreComponent
    {
        [JsonProperty("category")] public string Category { get; private set; }
        [JsonProperty("score")] public long Score { get; private set; }
        [JsonProperty("weight")] public int Weight { get; private set; }
    }

    public sealed class HarvestRank
    {
        [JsonProperty("publicId")] public string PublicId { get; private set; }

        [JsonProperty("rank", Required = Required.Always)]
        public int Rank { get; private set; }

        [JsonProperty("name", Required = Required.Always)]
        public string Name { get; private set; }

        [JsonProperty("score")] public long? Score { get; private set; }

        [JsonProperty("harvests")]
        public long Harvests { get; private set; }

        [JsonProperty("isYou", Required = Required.Always)]
        public bool IsYou { get; private set; }
    }
}
